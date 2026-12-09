using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using FMODUnity;

[ExecuteAlways]
public class MainMenuEchoController : MonoBehaviour
{
    [Header("Scene Navigation")]
    [SerializeField] private string _gameSceneName = "SampleScene_TestMap";

    [Header("Buttons")]
    [SerializeField] private Button _playButton;
    [SerializeField] private Button _settingsButton;
    [SerializeField] private Button _quitButton;

    [Header("Optional Hint")]
    [SerializeField] private CanvasGroup _clickHintGroup;
    [SerializeField] private float _hintDelay = 2.5f;

    [Header("Echo Wave Visuals")]
    [SerializeField] private Camera _menuCamera;
    [Tooltip("Скорость расхождения кольца")]
    [SerializeField] private float _waveSpeed = 4.0f;
    [Tooltip("Радиус белого кольца волны (и дистанция, на которой оно достаёт до краёв кнопки)")]
    [SerializeField] private float _maxWaveRadius = 2.4f;
    [Tooltip("Во сколько раз радиус подсветки стен/спрайтов шире кольца (1.0–1.2 = совпадает с кольцом)")]
    [SerializeField] private float _environmentRadiusMultiplier = 1.15f;
    [Tooltip("Сколько секунд стены и спрайты плавно гаснут ПОСЛЕ того, как до них дошла волна")]
    [SerializeField] private float _environmentFadeDuration = 3.5f;
    [Range(0.1f, 1f)]
    [SerializeField] private float _ringMaxAlpha = 0.6f;
    [SerializeField] private float _ringWidth = 0.03f;
    [SerializeField] private int _ringPointCount = 64;
    [Tooltip("Гарантирует, что один клик (одна волна) открывает максимум одну кнопку")]
    [SerializeField] private bool _oneButtonPerWave = true;
    [SerializeField] private float _buttonFadeInSpeed = 2.8f;

    [Header("FMOD Sound")]
    [SerializeField] private string _fmodClickEventPath = "event:/Clicks";

    private class MenuWave
    {
        public Vector2 Origin;
        public float RingRadius;
        public float EnvRadius;
        public float MaxEnvRadius;
        public float Age;
        public float ButtonLifeTime;
        public float EnvExpandTime;
        public float TotalEnvLifeTime;
        public bool HasRevealedButton;
        public LineRenderer Renderer;
    }

    private class RevealableButton
    {
        public RectTransform Rect;
        public CanvasGroup Group;
        public bool Revealed;
    }

    private readonly List<MenuWave> _activeWaves = new List<MenuWave>();
    private readonly List<LineRenderer> _pool = new List<LineRenderer>();
    private readonly List<RevealableButton> _buttons = new List<RevealableButton>();

    private readonly float[] _shaderWaveCenters = new float[32];
    private readonly float[] _shaderWaveRadii = new float[16];
    private readonly float[] _shaderWaveEnergies = new float[16];
    private readonly Vector4[] _shaderWaveColors = new Vector4[16];
    private readonly Vector3[] _worldCorners = new Vector3[4];

    private Vector3[] _ringBuffer;
    private Material _lineMaterial;
    private bool _anyClickDone;
    private float _idleTimer;

    private void Awake()
    {
        Shader.SetGlobalFloat("_EditMode", Application.isPlaying ? 0f : 1f);
        Shader.SetGlobalInt("_WaveCount", 0);
        Shader.SetGlobalFloat("_OccluderCount", 0f);

        if (!Application.isPlaying) return;

        if (_menuCamera == null)
            _menuCamera = Camera.main;

        _ringBuffer = new Vector3[_ringPointCount];
        Shader lineShader = Shader.Find("Sprites/Default");
        _lineMaterial = new Material(lineShader) { color = Color.white };

        SetupButton(_playButton, OnPlayClicked);
        SetupButton(_settingsButton, OnSettingsClicked);
        SetupButton(_quitButton, OnQuitClicked);

        if (_clickHintGroup != null)
        {
            _clickHintGroup.alpha = 0f;
            _clickHintGroup.blocksRaycasts = false;
            _clickHintGroup.interactable = false;
        }
    }

    private void OnEnable()
    {
        Shader.SetGlobalFloat("_EditMode", Application.isPlaying ? 0f : 1f);
        if (!Application.isPlaying)
        {
            Shader.SetGlobalInt("_WaveCount", 0);
            Shader.SetGlobalFloat("_OccluderCount", 0f);
        }
    }

    private void SetupButton(Button btn, UnityEngine.Events.UnityAction action)
    {
        if (btn == null) return;

        btn.onClick.AddListener(action);

        CanvasGroup cg = btn.GetComponent<CanvasGroup>();
        if (cg == null)
            cg = btn.gameObject.AddComponent<CanvasGroup>();

        cg.alpha = 0f;
        cg.interactable = false;
        cg.blocksRaycasts = false;

        _buttons.Add(new RevealableButton
        {
            Rect = btn.GetComponent<RectTransform>(),
            Group = cg,
            Revealed = false
        });
    }

    private void Update()
    {
        Shader.SetGlobalFloat("_EditMode", Application.isPlaying ? 0f : 1f);
        if (!Application.isPlaying) return;

        float dt = Time.deltaTime;

        if (!_anyClickDone && _clickHintGroup != null)
        {
            _idleTimer += dt;
            if (_idleTimer >= _hintDelay)
            {
                _clickHintGroup.alpha = Mathf.MoveTowards(_clickHintGroup.alpha, 0.35f, dt * 0.8f);
            }
        }
        else if (_anyClickDone && _clickHintGroup != null && _clickHintGroup.alpha > 0f)
        {
            _clickHintGroup.alpha = Mathf.MoveTowards(_clickHintGroup.alpha, 0f, dt * 3f);
        }

        bool mouseClicked = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        bool spacePressed = Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;

        if (mouseClicked || spacePressed)
        {
            Vector2 screenPos = mouseClicked && Mouse.current != null
                ? Mouse.current.position.ReadValue()
                : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

            SpawnEchoAtScreenPoint(screenPos);
            _anyClickDone = true;
        }

        UpdateWaves(dt);
        UploadWavesToShader();
        UpdateButtonsFadeIn(dt);
    }

    private void SpawnEchoAtScreenPoint(Vector2 screenPos)
    {
        if (_menuCamera == null) return;

        float zDist = Mathf.Abs(_menuCamera.transform.position.z);
        Vector3 worldPt = _menuCamera.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, zDist));
        worldPt.z = 0f;

        LineRenderer lr = GetOrCreateLineRenderer();
        lr.gameObject.SetActive(true);

        float speed = Mathf.Max(0.01f, _waveSpeed);
        float maxEnvRadius = _maxWaveRadius * Mathf.Max(1f, _environmentRadiusMultiplier);
        float expandTime = maxEnvRadius / speed;
        float fadeTime = Mathf.Max(0.1f, _environmentFadeDuration);

        _activeWaves.Add(new MenuWave
        {
            Origin = new Vector2(worldPt.x, worldPt.y),
            RingRadius = 0f,
            EnvRadius = 0f,
            MaxEnvRadius = maxEnvRadius,
            Age = 0f,
            ButtonLifeTime = _maxWaveRadius / speed,
            EnvExpandTime = expandTime,
            TotalEnvLifeTime = expandTime + fadeTime,
            HasRevealedButton = false,
            Renderer = lr
        });

        if (!string.IsNullOrEmpty(_fmodClickEventPath))
        {
            RuntimeManager.PlayOneShot(_fmodClickEventPath, worldPt);
        }
    }

    private static float EvaluateEnvEnergy(MenuWave w)
    {
        if (w.Age <= w.EnvExpandTime)
            return 1f;

        float fadeDuration = Mathf.Max(0.01f, w.TotalEnvLifeTime - w.EnvExpandTime);
        float t = Mathf.Clamp01((w.Age - w.EnvExpandTime) / fadeDuration);
        float linear = 1f - t;
        return linear * linear;
    }

    private void UpdateWaves(float dt)
    {
        for (int i = _activeWaves.Count - 1; i >= 0; i--)
        {
            MenuWave w = _activeWaves[i];
            w.Age += dt;
            w.RingRadius += _waveSpeed * dt;
            w.EnvRadius = Mathf.Min(w.MaxEnvRadius, w.EnvRadius + _waveSpeed * dt);

            float ringEnergy = Mathf.Clamp01(1f - w.Age / w.ButtonLifeTime);

            if (w.Age >= w.TotalEnvLifeTime && ringEnergy <= 0f)
            {
                if (w.Renderer != null)
                {
                    w.Renderer.positionCount = 0;
                    w.Renderer.gameObject.SetActive(false);
                    w.Renderer = null;
                }
                _activeWaves.RemoveAt(i);
                continue;
            }

            if (ringEnergy > 0f && w.Renderer != null)
            {
                w.Renderer.positionCount = _ringPointCount;
                for (int p = 0; p < _ringPointCount; p++)
                {
                    float angle = p * Mathf.PI * 2f / _ringPointCount;
                    _ringBuffer[p] = new Vector3(
                        w.Origin.x + Mathf.Cos(angle) * w.RingRadius,
                        w.Origin.y + Mathf.Sin(angle) * w.RingRadius,
                        0f
                    );
                }
                w.Renderer.SetPositions(_ringBuffer);

                float alpha = ringEnergy * _ringMaxAlpha;
                Color c = new Color(1f, 1f, 1f, alpha);
                w.Renderer.startColor = c;
                w.Renderer.endColor = c;

                float width = _ringWidth * Mathf.Clamp(ringEnergy, 0.2f, 1f);
                w.Renderer.startWidth = width;
                w.Renderer.endWidth = width;

                if (!_oneButtonPerWave || !w.HasRevealedButton)
                {
                    int bestIdx = -1;
                    float bestDist = float.MaxValue;

                    for (int b = 0; b < _buttons.Count; b++)
                    {
                        if (_buttons[b].Revealed) continue;

                        float dist = GetDistanceToButtonRect(_buttons[b].Rect, w.Origin);

                        if (w.RingRadius >= dist && dist < bestDist)
                        {
                            bestDist = dist;
                            bestIdx = b;
                        }
                    }

                    if (bestIdx >= 0)
                    {
                        _buttons[bestIdx].Revealed = true;
                        _buttons[bestIdx].Group.interactable = true;
                        _buttons[bestIdx].Group.blocksRaycasts = true;
                        w.HasRevealedButton = true;
                    }
                }
            }
            else if (w.Renderer != null)
            {
                w.Renderer.positionCount = 0;
                w.Renderer.gameObject.SetActive(false);
                w.Renderer = null;
            }
        }
    }

    private float GetDistanceToButtonRect(RectTransform rect, Vector2 waveOrigin)
    {
        rect.GetWorldCorners(_worldCorners);

        Canvas canvas = rect.GetComponentInParent<Canvas>();
        bool isOverlay = canvas != null && canvas.renderMode == RenderMode.ScreenSpaceOverlay && _menuCamera != null;
        float zDist = _menuCamera != null ? Mathf.Abs(_menuCamera.transform.position.z) : 10f;

        Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
        Vector2 max = new Vector2(float.MinValue, float.MinValue);

        for (int i = 0; i < 4; i++)
        {
            Vector3 pt = _worldCorners[i];
            if (isOverlay)
            {
                Vector3 sp = RectTransformUtility.WorldToScreenPoint(null, pt);
                pt = _menuCamera.ScreenToWorldPoint(new Vector3(sp.x, sp.y, zDist));
            }

            if (pt.x < min.x) min.x = pt.x;
            if (pt.y < min.y) min.y = pt.y;
            if (pt.x > max.x) max.x = pt.x;
            if (pt.y > max.y) max.y = pt.y;
        }

        float closestX = Mathf.Clamp(waveOrigin.x, min.x, max.x);
        float closestY = Mathf.Clamp(waveOrigin.y, min.y, max.y);

        return Vector2.Distance(waveOrigin, new Vector2(closestX, closestY));
    }

    private void UploadWavesToShader()
    {
        int count = Mathf.Min(16, _activeWaves.Count);
        int startIdx = _activeWaves.Count - count;

        for (int i = 0; i < count; i++)
        {
            MenuWave w = _activeWaves[startIdx + i];

            _shaderWaveCenters[i * 2] = w.Origin.x;
            _shaderWaveCenters[i * 2 + 1] = w.Origin.y;
            _shaderWaveRadii[i] = w.EnvRadius;
            _shaderWaveEnergies[i] = EvaluateEnvEnergy(w);
            _shaderWaveColors[i] = Vector4.zero;
        }

        for (int i = count; i < 16; i++)
        {
            _shaderWaveEnergies[i] = 0f;
            _shaderWaveColors[i] = Vector4.zero;
        }

        Shader.SetGlobalInt("_WaveCount", count);
        Shader.SetGlobalFloatArray("_WaveCenters", _shaderWaveCenters);
        Shader.SetGlobalFloatArray("_WaveRadii", _shaderWaveRadii);
        Shader.SetGlobalFloatArray("_WaveEnergies", _shaderWaveEnergies);
        Shader.SetGlobalVectorArray("_WaveColors", _shaderWaveColors);
    }

    private void UpdateButtonsFadeIn(float dt)
    {
        for (int i = 0; i < _buttons.Count; i++)
        {
            RevealableButton b = _buttons[i];
            if (!b.Revealed) continue;

            if (b.Group.alpha < 1f)
            {
                b.Group.alpha = Mathf.MoveTowards(b.Group.alpha, 1f, _buttonFadeInSpeed * dt);
            }
        }
    }

    private LineRenderer GetOrCreateLineRenderer()
    {
        for (int i = 0; i < _pool.Count; i++)
        {
            if (_pool[i] != null && !_pool[i].gameObject.activeSelf)
                return _pool[i];
        }

        GameObject go = new GameObject("MenuEchoRing_" + _pool.Count);
        go.transform.SetParent(transform, false);
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.material = _lineMaterial;
        lr.loop = true;
        lr.useWorldSpace = true;
        lr.alignment = LineAlignment.View;
        lr.sortingOrder = 500;
        lr.positionCount = 0;
        go.SetActive(false);
        _pool.Add(lr);
        return lr;
    }

    private void OnDestroy()
    {
        if (_lineMaterial != null)
        {
            if (Application.isPlaying)
                Destroy(_lineMaterial);
            else
                DestroyImmediate(_lineMaterial);
        }
    }

    private void OnPlayClicked()
    {
        if (!string.IsNullOrEmpty(_gameSceneName))
        {
            SceneManager.LoadScene(_gameSceneName);
        }
    }

    private void OnSettingsClicked()
    {
        Debug.Log("Настройки: раздел в разработке");
    }

    private void OnQuitClicked()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}