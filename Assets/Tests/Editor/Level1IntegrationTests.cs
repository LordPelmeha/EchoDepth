using System.Linq;
using FMODUnity;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public class Level1IntegrationTests
{
    [Test]
    public void Level1HasLocalAudioAndSpiderBindings()
    {
        const string path = "Assets/Scenes/Level1.unity";
        var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
        bool preview = !scene.isLoaded;
        if (preview) scene = EditorSceneManager.OpenPreviewScene(path);
        try
        {
            var components = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Component>(true)).ToArray();
            Assert.IsFalse(components.Any(c => c == null));
            Assert.AreEqual(1, components.OfType<StudioListener>().Count());
            Assert.AreEqual(2, components.OfType<ListenerAI>().Count());
            Assert.AreEqual(2, components.OfType<EcholocatorEnemy>().Count());
            var player = components.OfType<PlayerSoundSystem>().Single();
            CheckEvent(player, "_StepEmitter", "Steps");
            CheckEvent(player, "_SprintStepEmitter", "Run");
            CheckEvent(player, "_ClickEmitter", "Clicks_2");
            CheckEvent(player.GetComponent<Taser>(), "TazerEmitter", "Tazer");
            CheckEvent(player.GetComponent<PlayerHealth>(), "_deathEmitter", "Death");
            foreach (var enemy in components.OfType<EcholocatorEnemy>())
            {
                CheckEvent(enemy, "_clickEmitter", "EL_Clicks");
                CheckEvent(enemy, "_stunEmitter", "SP_stun");
                var bridge = enemy.GetComponent<SpiderAnimatorBridge>();
                CheckEvent(bridge, "_stepEmitter", "EL_Steps");
                CheckEvent(bridge, "_walkEmitter", "SP_walk");
                CheckEvent(bridge, "_mandiblesEmitter", "SP_mandibles");
                Assert.IsNotNull(enemy.GetComponentInChildren<Animator>().runtimeAnimatorController);
                var master = new SerializedObject(enemy).FindProperty("_SpriteRenderer").objectReferenceValue;
                Assert.AreEqual(master, new SerializedObject(enemy.GetComponent<SpiderRevealSync>())
                    .FindProperty("_master").objectReferenceValue);
                Assert.IsTrue(((SpriteRenderer)master).transform.IsChildOf(enemy.transform));
            }
        }
        finally
        {
            if (preview) EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    private static void CheckEvent(Component owner, string field, string path)
    {
        var emitter = new SerializedObject(owner).FindProperty(field).objectReferenceValue as StudioEventEmitter;
        Assert.IsNotNull(emitter, field);
        Assert.AreEqual(owner.gameObject, emitter.gameObject);
        Assert.AreEqual("event:/" + path, emitter.EventReference.Path);
        Assert.IsFalse(emitter.EventReference.Guid.IsNull);
    }
}
