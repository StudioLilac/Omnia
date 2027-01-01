using System.Linq;
using NUnit.Framework;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public class RenderingConfigurationTests {
    [Test]
    public void MainCameraUsesUrpPixelSnappingWithCinemachine() {
        var main = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Camera/Main Camera.prefab");
        var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Camera/Player Camera.prefab");
        var camera = main.GetComponent<Camera>();
        var pixelCamera = main.GetComponent<PixelPerfectCamera>();

        Assert.That(camera.orthographic, Is.True);
        Assert.That(camera.allowHDR || camera.allowMSAA || camera.allowDynamicResolution, Is.False);
        Assert.That(pixelCamera, Is.Not.Null);
        Assert.That(pixelCamera.assetsPPU, Is.EqualTo(32));
        Assert.That(pixelCamera.gridSnapping, Is.EqualTo(PixelPerfectCamera.GridSnapping.PixelSnapping));
        Assert.That(player.GetComponent<CinemachinePixelPerfect>(), Is.Not.Null);
    }

    [Test]
    public void TutorialOverridesVolumeMaskOnTheInheritedCameraComponent() {
        var scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/4_Tutorial.unity");
        try {
            var main = scene.GetRootGameObjects().Single(root => root.CompareTag("MainCamera"));
            var components = main.GetComponents<UniversalAdditionalCameraData>();

            Assert.That(components, Has.Length.EqualTo(1));
            Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(components[0]), Is.Not.Null);
            int effectsLayer = LayerMask.NameToLayer("PostProcessFX");
            Assert.That(effectsLayer, Is.GreaterThanOrEqualTo(0));
            Assert.That(components[0].volumeLayerMask.value, Is.EqualTo((1 << effectsLayer) | 1));
        } finally {
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    [Test]
    public void UnusedNotoSerifFontIsOutsideResources() {
        Assert.That(Resources.Load("Fonts & Materials/NotoSerif-VariableFont_wdth,wght SDF"), Is.Null);
    }
}
