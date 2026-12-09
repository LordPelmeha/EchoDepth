# Отчёт об изменениях в проекте «Echo Depth» (ветка `map_2`)

Дата сессии: **09.12.2026**

---

## Сводная таблица затронутых файлов

| Статус | Путь к файлу / ресурсу | Назначение |
| :--- | :--- | :--- |
| **Изменён** | `Assets/Scripts/Geometry/WallMesh.cs` | Генерация 2D-меша стены (`MeshFilter`) по точкам `PolygonCollider2D` с равномерной бесшовной развёрткой текстур (World-Space UV) и защитой от общего меша при клонировании (`Ctrl+D`). |
| **Создан** | `Assets/Scripts/UI/MainMenuEchoController.cs` | Контроллер главного меню: запуск эхо-волн от клика мыши / пробела, FMOD-звук щелчка, поочерёдное проявление UI-кнопок, временная подсветка стен и спрайтов окружения через шейдер `Echo Depth/EchoReveal`, переходы между сценами. |
| **Создана (сцена)** | `Assets/Scenes/MainMenu.unity` | Сцена главного меню (заголовок `Echo Depth`, кнопки `ИГРАТЬ` / `НАСТРОЙКИ` / `ВЫХОД`, камера с `FMOD Studio Listener`, стены и декорации окружения). |
| **Созданы (ассеты)** | `Assets/TextMesh Pro/...` и шрифт `CormorantGaramond-SemiBold SDF.asset` | Базовые шейдеры/ресурсы TextMeshPro и динамический шрифтовой ассет `Cormorant Garamond SemiBold` с поддержкой латиницы и кириллицы. |
| **Настроен (ассет)** | Текстура стены (для `Mat_Walls`) | Параметр импорта `Wrap Mode` переведён в `Repeat` для корректного бесшовного тайлинга по мировым UV. |

---

## 1. Изменённый файл: `Assets/Scripts/Geometry/WallMesh.cs`

### За что отвечает файл
Компонент `WallMeshFromCollider` строит полигональный 3D/2D-меш (`MeshFilter`) напрямую из контура физического коллайдера `PolygonCollider2D` методом отсечения ушей (`Triangulate`), чтобы визуальная форма стены с материалом `Mat_Walls` (`Echo Depth/EchoReveal`) на 100% совпадала с физической геометрией уровня.

### Какие проблемы были решены
1. **Баг клонирования через `Ctrl+D` (`sharedMesh`):** раньше дубликаты сегментов стен ссылались на один и тот же экземпляр `Mesh`, из-за чего правка вершин на новом куске стены перетирала меш старого, а сгенерированные меши сериализовались внутрь файла `.unity`.
2. **Растяжение текстуры и швы между сегментами:** раньше UV нормализовались в `0..1` по `bounds` каждого отдельного сегмента (`Clamp01`), поэтому на широких стенах рисунок растягивался, а на узких сжимался. Переведено на **World-Space UV** (`worldPt * _uvScale`).
3. **Обновление в реальном времени в Редакторе:** добавлен `[ExecuteAlways]` и отслеживание перетаскивания точек `PolygonCollider2D` прямо в окне `Scene` без ручного нажатия `Rebuild Mesh`.

### Подробный построчный разбор изменений (`diff` относительно исходной версии из ветки `map_2`)

```diff
 using UnityEngine;
 
+[ExecuteAlways]
 [RequireComponent(typeof(PolygonCollider2D))]
 [RequireComponent(typeof(MeshFilter))]
 [RequireComponent(typeof(MeshRenderer))]
 public class WallMeshFromCollider : MonoBehaviour
 {
+    [Header("UV Settings")]
+    [Tooltip("Масштаб текстуры в мировых координатах (меньше = крупнее рисунок). Также можно крутить Tiling на самом Mat_Walls.")]
+    [SerializeField] private float _uvScale = 0.25f;
+
+    private Mesh _ownedMesh;
+
     private void Awake()
     {
         RebuildMesh();
     }
 
+    private void OnEnable()
+    {
+        RebuildMesh();
+    }
+
 #if UNITY_EDITOR
     private void OnValidate()
     {
         if (!Application.isPlaying)
-            RebuildMesh();
+        {
+            UnityEditor.EditorApplication.delayCall += SafeRebuildInEditor;
+        }
+    }
+
+    private void SafeRebuildInEditor()
+    {
+        if (this == null) return;
+        RebuildMesh();
+    }
+
+    private Vector2[] _lastEditorPoints;
+    private Matrix4x4 _lastLocalToWorld;
+    private float _lastUvScale;
+
+    private void Update()
+    {
+        if (Application.isPlaying) return;
+
+        var poly = GetComponent<PolygonCollider2D>();
+        if (poly == null || poly.pathCount == 0) return;
+
+        Vector2[] pts = poly.GetPath(0);
+        if (HasPointsChanged(pts) || _lastLocalToWorld != transform.localToWorldMatrix || !Mathf.Approximately(_lastUvScale, _uvScale))
+        {
+            RebuildMesh();
+        }
+    }
+
+    private bool HasPointsChanged(Vector2[] current)
+    {
+        if (_lastEditorPoints == null || _lastEditorPoints.Length != current.Length)
+            return true;
+
+        for (int i = 0; i < current.Length; i++)
+        {
+            if (_lastEditorPoints[i] != current[i])
+                return true;
+        }
+        return false;
     }
 #endif
 
+    private void OnDestroy()
+    {
+        if (_ownedMesh != null)
+        {
+            if (Application.isPlaying)
+                Destroy(_ownedMesh);
+            else
+                DestroyImmediate(_ownedMesh);
+
+            _ownedMesh = null;
+        }
+    }
+
     [ContextMenu("Rebuild Mesh")]
     public void RebuildMesh()
     {
         var poly = GetComponent<PolygonCollider2D>();
         var mf = GetComponent<MeshFilter>();
         if (poly == null || mf == null || poly.pathCount == 0) return;
 
         Vector2[] points = poly.GetPath(0);
         if (points.Length < 3) return;
 
+#if UNITY_EDITOR
+        _lastEditorPoints = (Vector2[])points.Clone();
+        _lastLocalToWorld = transform.localToWorldMatrix;
+        _lastUvScale = _uvScale;
+#endif
+
         // Триангуляция простого 2D-полигона (метод отсечения ушей)
         int[] indices = Triangulate(points);
         if (indices == null || indices.Length == 0) return;
 
         Vector3[] vertices = new Vector3[points.Length];
         Vector2[] uvs = new Vector2[points.Length];
 
-        // Нормализуем UV в 0..1 по bounding box, чтобы потом легко легла любая текстура
-        Bounds bounds = poly.bounds;
-        float w = Mathf.Max(0.0001f, bounds.size.x);
-        float h = Mathf.Max(0.0001f, bounds.size.y);
+        float scale = Mathf.Max(0.0001f, _uvScale);
 
+        // World-space UV: текстура ложится равномерно по всей карте без растяжений и швов на стыках сегментов
         for (int i = 0; i < points.Length; i++)
         {
             vertices[i] = new Vector3(points[i].x, points[i].y, 0f);
             Vector3 worldPt = transform.TransformPoint(points[i]);
-            uvs[i] = new Vector2(
-                Mathf.Clamp01((worldPt.x - bounds.min.x) / w),
-                Mathf.Clamp01((worldPt.y - bounds.min.y) / h)
-            );
+            uvs[i] = new Vector2(worldPt.x * scale, worldPt.y * scale);
         }
 
-        Mesh mesh = mf.sharedMesh;
-        if (mesh == null)
+        string expectedMeshName = $"WallPolygonMesh_{GetInstanceID()}";
+
+        if (_ownedMesh == null || mf.sharedMesh != _ownedMesh || _ownedMesh.name != expectedMeshName)
         {
-            mesh = new Mesh();
-            mesh.name = "WallPolygonMesh";
-            mf.sharedMesh = mesh;
+            _ownedMesh = new Mesh
+            {
+                name = expectedMeshName,
+                hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild
+            };
+            mf.sharedMesh = _ownedMesh;
         }
         else
         {
-            mesh.Clear();
+            _ownedMesh.Clear();
         }
 
-        mesh.vertices = vertices;
-        mesh.uv = uvs;
-        mesh.triangles = indices;
-        mesh.RecalculateNormals();
-        mesh.RecalculateBounds();
+        _ownedMesh.vertices = vertices;
+        _ownedMesh.uv = uvs;
+        _ownedMesh.triangles = indices;
+        _ownedMesh.RecalculateNormals();
+        _ownedMesh.RecalculateBounds();
     }
```

#### Краткая сводка по строкам `WallMesh.cs`:
* **Удалено:**
  * Расчёт локально-нормализованных UV через `Bounds bounds = poly.bounds`, `Mathf.Clamp01((worldPt.x - bounds.min.x) / w)` и `y` (бывшие строки `35–49`).
  * Прямое переиспользование `mf.sharedMesh` с фиксированным именем `"WallPolygonMesh"`, приводившее к перезаписи чужого меша при `Ctrl+D` (бывшие строки `51–69`).
  * Прямой вызов `RebuildMesh()` внутри `OnValidate()` (бывшая строка `16`), вызывавший предупреждения сериализации Unity.
* **Добавлено:**
  * Атрибут `[ExecuteAlways]` для работы в Редакторе и Play Mode.
  * Сериализованное поле `_uvScale = 0.25f` и расчёт мировых координат текстуры `uvs[i] = new Vector2(worldPt.x * scale, worldPt.y * scale)`.
  * Поле `_ownedMesh`, проверка уникального имени `$"WallPolygonMesh_{GetInstanceID()}"` и флаги `HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild`, гарантирующие независимый меш у каждого сегмента и чистый файл сцены.
  * Методы `OnEnable()`, `OnDestroy()` (очистка меша из памяти), `SafeRebuildInEditor()` через `EditorApplication.delayCall` и редакторский `Update()` + `HasPointsChanged()` для мгновенного перестроения меша при перетаскивании точек коллайдера мышкой.
* **Оставлено без изменений:**
  * Статические методы триангуляции `Triangulate`, `Snip`, `InsideTriangle` и `TriangleNormalZ` — все unit-тесты в `Assets/Tests/Editor/WallMeshWindingTests.cs` полностью совместимы.

---

## 2. Созданный файл: `Assets/Scripts/UI/MainMenuEchoController.cs`

### За что отвечает файл
Самодостаточный контроллер сцены главного меню (`MainMenu.unity`), объединяющий UI и фирменную механику эхолокации игры:

1. **Инициализация кнопок (`SetupButton`):** автоматически навешивает/настраивает `CanvasGroup` на кнопки `ИГРАТЬ`, `НАСТРОЙКИ`, `ВЫХОД`, скрывая их (`alpha = 0`) и отключая кликабельность (`interactable = false`, `blocksRaycasts = false`) до момента, пока до них не дойдёт звуковая волна.
2. **Генерация эхо-импульса (`SpawnEchoAtScreenPoint`):** по нажатию ЛКМ или клавиши `Space` (через новую `UnityEngine.InputSystem`) переводит экранные координаты курсора в мировые, запускает волну и проигрывает пространственный звук щелчка в FMOD (`RuntimeManager.PlayOneShot("event:/Clicks", worldPt)`).
3. **Отрисовка колец и пул объектов (`UpdateWaves`, `GetOrCreateLineRenderer`):** рисует расходящееся белое кольцо на `LineRenderer` с переиспользованием объектов из пула и корректным освобождением ссылки (`w.Renderer = null`) после затухания кольца.
4. **Точное обнаружение кнопок (`GetDistanceToButtonRect`, `UpdateButtonsFadeIn`):** вычисляет расстояние от центра волны до ближайшего края мирового прямоугольника кнопки (`GetWorldCorners`), открывает не более одной кнопки за один клик (`_oneButtonPerWave = true`) и плавно проявляет открытые кнопки навсегда.
5. **Интеграция со стенами и спрайтами окружения (`UploadWavesToShader`, `EvaluateEnvEnergy`, `[ExecuteAlways]`):**
   * В режиме Редактора выставляет глобал `_EditMode = 1`, чтобы левел-дизайнер видел расставляемые стены и спрайты.
   * В Play Mode выставляет `_EditMode = 0` и передаёт до 16 активных волн в глобальные массивы шейдера `Echo Depth/EchoReveal` (`_WaveCount`, `_WaveCenters`, `_WaveRadii`, `_WaveEnergies`, `_WaveColors`), обеспечивая плавное затухание стен и декораций в течение `_environmentFadeDuration` секунд.
6. **Навигация (`OnPlayClicked`, `OnSettingsClicked`, `OnQuitClicked`):** загружает игровую сцену (`SceneManager.LoadScene`), логирует заглушку настроек и корректно закрывает игру (`Application.Quit()` / выход из Play Mode в редакторе).
