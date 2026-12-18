using System.IO;
using UnityEngine;
using UnityEditor;

// ============================================================
// EchoDepthPrefabCreator (v3 — коллайдер автоматически под размер спрайта)
// Автоматическое создание префабов колонн и костей для Level1.
//
// Куда положить: Assets/Scripts/Editor/EchoDepthPrefabCreator.cs
// Как запустить: меню Unity -> EchoDepth -> Create Column & Bone Prefabs
//
// ВАЖНО (фикс чёрной «выемки» на колоннах от эха):
// EchoReveal считает окклюдером AABB коллайдера. Если спрайт больше коллайдера,
// дальняя от волны часть спрайта затеняется СОБСТВЕННЫМ AABB и чернеет.
// Поэтому v3 строит PolygonCollider2D по реальному размеру спрайта
// (sprite.rect / pixelsPerUnit, эллипс + 5% запас), а не по фикс. радиусу.
//
// Что делает: создаёт папку Assets/Prefabs/ и префабы:
//   Column_<ИмяСпрайта> (+ опционально Column_<ИмяСпрайта>_Broken)
//   Bone_Skull, Bone_Ribcage, Bone_Bones
//
// Mat_EnvSprite НЕ обязателен: если поле пустое, префабы создадутся
// с обычным спрайтовым материалом (видны в редакторе, но не светятся от эха).
// Создать Mat_EnvSprite: Create -> Material, Shader = Echo Depth/EchoReveal,
// Contour Color = белый, MainTex = пусто.
// ============================================================

public class EchoDepthPrefabCreator : EditorWindow
{
    [MenuItem("EchoDepth/Create Column & Bone Prefabs")]
    private static void ShowWindow()
    {
        GetWindow<EchoDepthPrefabCreator>("EchoDepth Prefabs");
    }

    [Header("Колонны (можно несколько!)")]
    public Sprite[] columnSprites;
    public bool createBrokenVariants = true;

    [Header("Кости")]
    public Sprite skullSprite;
    public Sprite ribcageSprite;
    public Sprite bonesSprite;

    [Header("Материал эха (Mat_EnvSprite, опционально)")]
    public Material echoMaterial;

    [Header("Коллайдер колонны")]
    [Tooltip("Используется только если спрайт не назначен. Если спрайт назначен — коллайдер строится по его размеру автоматически.")]
    public float fallbackColumnRadius = 0.5f;
    public int columnPoints = 8;
    public int columnSortingOrder = 10;
    public int boneSortingOrder = 2;

    private SerializedObject _so;
    private SerializedProperty _columnSpritesProp;
    private string _status = "Перетащи спрайты и нажми кнопку ниже.";

    private void OnEnable()
    {
        _so = new SerializedObject(this);
        _columnSpritesProp = _so.FindProperty("columnSprites");
    }

    private void OnGUI()
    {
        GUILayout.Label("Создание префабов: колонны и кости", EditorStyles.boldLabel);

        if (echoMaterial == null)
        {
            EditorGUILayout.HelpBox(
                "Mat_EnvSprite не назначен: префабы создадутся, но не будут светиться от эха.\n" +
                "Создай материал: Create -> Material, Shader = Echo Depth/EchoReveal, Contour Color = белый, MainTex = пусто.",
                MessageType.Warning);
        }
        else
        {
            EditorGUILayout.HelpBox(
                "Коллайдер колонны автоматически подгонится под размер спрайта (фикс чёрной выемки от эха).\n" +
                "Колонна: SpriteRenderer + PolygonCollider2D + Rigidbody2D + WallSteamAudioExtruder.\n" +
                "Кости: только SpriteRenderer без коллайдера.",
                MessageType.Info);
        }

        _so.Update();
        EditorGUILayout.PropertyField(_columnSpritesProp, true);
        _so.ApplyModifiedProperties();

        createBrokenVariants = EditorGUILayout.Toggle("Создавать ещё и сломанные варианты (_Broken)", createBrokenVariants);

        skullSprite = (Sprite)EditorGUILayout.ObjectField("Спрайт черепа", skullSprite, typeof(Sprite), false);
        ribcageSprite = (Sprite)EditorGUILayout.ObjectField("Спрайт грудной клетки", ribcageSprite, typeof(Sprite), false);
        bonesSprite = (Sprite)EditorGUILayout.ObjectField("Спрайт костей", bonesSprite, typeof(Sprite), false);

        echoMaterial = (Material)EditorGUILayout.ObjectField("Материал Mat_EnvSprite", echoMaterial, typeof(Material), false);

        fallbackColumnRadius = EditorGUILayout.FloatField("Радиус коллайдера (если спрайт не задан)", fallbackColumnRadius);
        columnPoints = EditorGUILayout.IntField("Точек в полигоне колонны", columnPoints);
        columnSortingOrder = EditorGUILayout.IntField("Sorting Order колонны", columnSortingOrder);
        boneSortingOrder = EditorGUILayout.IntField("Sorting Order костей", boneSortingOrder);

        GUILayout.Space(10f);
        if (GUILayout.Button("Создать все префабы", GUILayout.Height(32f)))
        {
            CreateAllPrefabs();
        }

        GUILayout.Space(6f);
        EditorGUILayout.HelpBox(_status, MessageType.None);
    }

    private void CreateAllPrefabs()
    {
        string folder = "Assets/Prefabs";
        if (!AssetDatabase.IsValidFolder(folder))
        {
            AssetDatabase.CreateFolder("Assets", "Prefabs");
        }

        int created = 0;

        if (columnSprites != null)
        {
            foreach (Sprite sprite in columnSprites)
            {
                if (sprite == null) continue;

                string baseName = "Column_" + SanitizeFileName(sprite.name);

                created += CreateColumnPrefab(
                    Path.Combine(folder, baseName + ".prefab"),
                    sprite, echoMaterial,
                    Vector3.one, Quaternion.identity);

                if (createBrokenVariants)
                {
                    created += CreateColumnPrefab(
                        Path.Combine(folder, baseName + "_Broken.prefab"),
                        sprite, echoMaterial,
                        new Vector3(1f, 0.55f, 1f),
                        Quaternion.Euler(0f, 0f, 12f));
                }
            }
        }

        created += CreateBonePrefab(Path.Combine(folder, "Bone_Skull.prefab"), skullSprite, echoMaterial);
        created += CreateBonePrefab(Path.Combine(folder, "Bone_Ribcage.prefab"), ribcageSprite, echoMaterial);
        created += CreateBonePrefab(Path.Combine(folder, "Bone_Bones.prefab"), bonesSprite, echoMaterial);

        AssetDatabase.Refresh();
        _status = $"Готово! Создано префабов: {created}. Смотри папку Assets/Prefabs/.";
        Debug.Log($"[EchoDepth] {_status}");
    }

    private int CreateColumnPrefab(string prefabPath, Sprite sprite, Material material, Vector3 scale, Quaternion rotation)
    {
        GameObject go = new GameObject("Column");
        go.transform.localScale = scale;
        go.transform.localRotation = rotation;

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        if (material != null) sr.material = material;
        sr.sortingOrder = columnSortingOrder;

        PolygonCollider2D col = go.AddComponent<PolygonCollider2D>();
        col.SetPath(0, CreateColliderPoints(sprite, Mathf.Max(0.1f, fallbackColumnRadius), Mathf.Clamp(columnPoints, 3, 16)));

        Rigidbody2D rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Static;

        WallSteamAudioExtruder extruder = go.AddComponent<WallSteamAudioExtruder>();
        extruder.RebuildAudioMesh();

        PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
        DestroyImmediate(go);
        return 1;
    }

    private int CreateBonePrefab(string prefabPath, Sprite sprite, Material material)
    {
        GameObject go = new GameObject("Bone");

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        if (material != null) sr.material = material;
        sr.sortingOrder = boneSortingOrder;

        PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
        DestroyImmediate(go);
        return 1;
    }

    // Строим точки коллайдера по РЕАЛЬНОМУ размеру спрайта (эллипс + 5% запас),
    // чтобы весь спрайт лежал внутри AABB коллайдера и эхо его не затеняло.
    private static Vector2[] CreateColliderPoints(Sprite sprite, float fallbackRadius, int count)
    {
        float halfW, halfH;
        if (sprite != null)
        {
            halfW = sprite.rect.width / sprite.pixelsPerUnit * 0.5f * 1.05f;
            halfH = sprite.rect.height / sprite.pixelsPerUnit * 0.5f * 1.05f;
        }
        else
        {
            halfW = halfH = fallbackRadius;
        }

        Vector2[] points = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            float angle = (360f / count) * i * Mathf.Deg2Rad;
            points[i] = new Vector2(Mathf.Cos(angle) * halfW, Mathf.Sin(angle) * halfH);
        }
        return points;
    }

    private static string SanitizeFileName(string name)
    {
        foreach (char c in Path.GetInvalidFileNameChars())
        {
            name = name.Replace(c, '_');
        }
        return name;
    }
}
