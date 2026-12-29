using UnityEditor;
using UnityEngine;

// ============================================================
// SpiderClipCleaner — редакторный инструмент.
// Вырезает из клипов кривые, которые анимируют САМ КОРЕНЬ Animator
// (binding с пустым path). Именно они перетаскивают SpiderRig
// в координаты (-4, 10.93) из старого проекта.
//
// Куда положить: Assets/Editor/SpiderClipCleaner.cs
// (папка обязательно должна называться Editor, иначе Unity не соберёт)
//
// Меню: Tools -> EchoDepth -> 1. Показать кривые корня
//       Tools -> EchoDepth -> 2. Удалить кривые корня (Spider Clips)
// ============================================================

public static class SpiderClipCleaner
{
    private const string ClipsFolder = "Assets/Animations";

    private static bool IsRootTransformCurve(EditorCurveBinding b)
    {
        if (!string.IsNullOrEmpty(b.path)) return false;

        string p = b.propertyName;
        return p.StartsWith("m_LocalPosition")
            || p.StartsWith("m_LocalRotation")
            || p.StartsWith("m_LocalEulerAngles")
            || p.StartsWith("m_LocalScale");
    }

    [MenuItem("Tools/EchoDepth/1. Показать кривые корня")]
    public static void Report()
    {
        var guids = AssetDatabase.FindAssets("t:AnimationClip", new[] { ClipsFolder });
        int total = 0;

        foreach (var guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null) continue;

            int found = 0;
            foreach (var b in AnimationUtility.GetCurveBindings(clip))
            {
                if (IsRootTransformCurve(b))
                {
                    found++;
                    Debug.Log($"[SpiderClipCleaner] {clip.name} -> кривая корня: {b.propertyName}", clip);
                }
            }

            if (found > 0)
                Debug.LogWarning($"[SpiderClipCleaner] {clip.name}: найдено кривых корня = {found}", clip);

            total += found;
        }

        Debug.Log($"[SpiderClipCleaner] Всего кривых корня в {ClipsFolder}: {total}. " +
                  (total > 0 ? "Запусти пункт 2, чтобы удалить." : "Всё чисто."));
    }

    [MenuItem("Tools/EchoDepth/2. Удалить кривые корня (Spider Clips)")]
    public static void Strip()
    {
        var guids = AssetDatabase.FindAssets("t:AnimationClip", new[] { ClipsFolder });
        int clipsChanged = 0;
        int curvesRemoved = 0;

        foreach (var guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null) continue;

            int removed = 0;
            foreach (var b in AnimationUtility.GetCurveBindings(clip))
            {
                if (!IsRootTransformCurve(b)) continue;

                // null-кривая = удалить биндинг из клипа
                AnimationUtility.SetEditorCurve(clip, b, null);
                removed++;
                Debug.Log($"[SpiderClipCleaner] {clip.name}: удалена {b.propertyName}", clip);
            }

            if (removed > 0)
            {
                EditorUtility.SetDirty(clip);
                clipsChanged++;
                curvesRemoved += removed;
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[SpiderClipCleaner] Готово. Клипов изменено: {clipsChanged}, кривых удалено: {curvesRemoved}. " +
                  "Теперь Play — паук должен остаться на месте.");
    }
}
