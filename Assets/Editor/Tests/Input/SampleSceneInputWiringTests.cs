using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SampleSceneInputWiringTests
{
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";

    [Test]
    public void BowlingPlayer_UsesBowlingKinectInputHost()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Assert.IsTrue(scene.IsValid(), "SampleScene could not be loaded.");

        GameObject bowling = FindRoot(scene, "Bowling");
        Assert.IsNotNull(bowling, "Bowling root was not found.");

        PlayerController controller = bowling.GetComponent<PlayerController>();
        PlayerInputSourceHost inputHost = bowling.GetComponent<PlayerInputSourceHost>();

        Assert.IsNotNull(controller, "Bowling.PlayerController was not found.");
        Assert.IsNotNull(inputHost, "Bowling.PlayerInputSourceHost was not found.");
        Assert.AreSame(inputHost, controller.inputSourceHost);
        Assert.AreEqual(PlayerInputSourceKind.KinectBridge, inputHost.inputSource);
    }

    private static GameObject FindRoot(Scene scene, string objectName)
    {
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i].name == objectName)
            {
                return roots[i];
            }
        }

        return null;
    }
}
