// DEV ONLY: lives in this repo's Assets/Editor, is not part of the published
// package. Menu: Tools > Pickup Storm Blocker > Dev - Render thumbnails Poses
// the example scene in edit mode (a storm over the mannequin, then the blocked
// moment), renders both from one fixed camera into docs/media/, and reloads the
// scene so nothing staged is saved.
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class PickupStormBlockerThumbnail
{
    const string ScenePath = "Packages/vip.afterdarkclub.pickupstormblocker/Samples/ExampleScene/PickupStormBlockerExample.unity";
    const string OutDir = "docs/media";
    const int Width = 1200, Height = 900;      // 4:3, what VRChat uses for world thumbnails

    [MenuItem("Tools/Pickup Storm Blocker/Dev - Render thumbnails", false, 2101)]
    public static void Render()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Pickup Storm Blocker", "Leave Play Mode first.", "OK");
            return;
        }
        if (!File.Exists(ScenePath))
        {
            EditorUtility.DisplayDialog("Pickup Storm Blocker", "Build the example scene first (Dev - Build example scene).", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Directory.CreateDirectory(OutDir);

        var mannequin = GameObject.Find("Mannequin");
        var pickups = GameObject.Find("Pickups");
        var status = GameObject.Find("StatusSigns");
        if (!mannequin || !pickups || !status)
        {
            EditorUtility.DisplayDialog("Pickup Storm Blocker", "The scene does not look like the built example scene (Mannequin, Pickups or StatusSigns is missing). Rebuild it first.", "OK");
            return;
        }
        var figure = mannequin.transform.Find("Figure");
        var headTarget = mannequin.transform.Find("StormTarget_Head");
        var bubble = mannequin.transform.Find("SpeechBubble/BubbleText/Text");
        var bubbleText = bubble ? bubble.GetComponent<Text>() : null;

        var cameraGo = new GameObject("ThumbnailCamera");
        var camera = cameraGo.AddComponent<Camera>();
        camera.fieldOfView = 52f;
        camera.nearClipPlane = .1f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        cameraGo.transform.position = new Vector3(-2.1f, 2.5f, .9f);
        cameraGo.transform.LookAt(new Vector3(.45f, 3.05f, 9.5f));

        // ---- Shot 1: the storm ----------------------------------------------
        Random.InitState(11);
        Vector3 flameBase = headTarget.position + Vector3.up * .25f;
        foreach (Transform pickup in pickups.transform)
        {
            float h = Random.value; h = h * h;
            float r = .34f * (1f - h) * Mathf.Sqrt(Random.value);
            float a = Random.value * Mathf.PI * 2f;
            pickup.position = flameBase + new Vector3(Mathf.Cos(a) * r, h * 1.25f, Mathf.Sin(a) * r);
            pickup.rotation = Random.rotation;
        }
        Pose(figure, 162f, -138f, 14f, -10f, 1.9f, 1.7f, 7f, .05f);
        if (bubbleText) bubbleText.text = "MY FRAMES!";
        Signs(status.transform, "StormSign");
        Strips(new Color(1f, .1f, .1f));
        Shoot(camera, OutDir + "/thumbnail-storm.png");

        // ---- Shot 2: blocked ------------------------------------------------
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);     // everything back home
        mannequin = GameObject.Find("Mannequin");
        status = GameObject.Find("StatusSigns");
        figure = mannequin.transform.Find("Figure");
        bubble = mannequin.transform.Find("SpeechBubble/BubbleText/Text");
        bubbleText = bubble ? bubble.GetComponent<Text>() : null;
        cameraGo = new GameObject("ThumbnailCamera");
        camera = cameraGo.AddComponent<Camera>();
        camera.fieldOfView = 52f;
        camera.nearClipPlane = .1f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        cameraGo.transform.position = new Vector3(-2.1f, 2.5f, .9f);
        cameraGo.transform.LookAt(new Vector3(.45f, 3.05f, 9.5f));
        Pose(figure, 142f, -142f, 0f, -8f, 1.1f, .9f, 0f, .16f);
        if (bubbleText) bubbleText.text = "Not today, item mover.";
        Signs(status.transform, "LockedSign");
        Strips(new Color(1f, .3f, .65f));
        Shoot(camera, OutDir + "/thumbnail-blocked.png");

        // Discard everything staged.
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        EditorUtility.DisplayDialog("Pickup Storm Blocker",
            "Rendered two candidates into " + OutDir + ":\n\nthumbnail-storm.png\nthumbnail-blocked.png\n\nThe scene was reloaded; nothing staged was saved.", "OK");
    }

    /// <summary>Arms in degrees out from the body (180 is straight up), eyes
    /// and mouth as multipliers.</summary>
    static void Pose(Transform figure, float armLeft, float armRight, float headYaw, float headTilt, float eye, float mouthOpen, float lean, float lift)
    {
        if (!figure) return;
        figure.localPosition += Vector3.up * lift;
        figure.localRotation = Quaternion.Euler(0f, 0f, lean);
        var left = figure.Find("Shoulder_L");
        var right = figure.Find("Shoulder_R");
        var head = figure.Find("Head");
        if (left) left.localRotation = Quaternion.Euler(0f, 0f, -armLeft);
        if (right) right.localRotation = Quaternion.Euler(0f, 0f, -armRight);
        if (!head) return;
        head.localRotation = Quaternion.Euler(headTilt, headYaw, 0f);
        foreach (var name in new[] { "Eye_L", "Eye_R" })
        {
            var e = head.Find(name);
            if (e) e.localScale *= eye;
        }
        var mouth = head.Find("Mouth");
        if (mouth) mouth.localScale = new Vector3(mouth.localScale.x, mouth.localScale.y * mouthOpen, mouth.localScale.z);
    }

    static void Signs(Transform status, string show)
    {
        foreach (var name in new[] { "IdleSign", "GuardOffSign", "StormSign", "LockedSign" })
        {
            var sign = status.Find(name);
            if (sign) sign.gameObject.SetActive(name == show);
        }
    }

    static void Strips(Color color)
    {
        var block = new MaterialPropertyBlock();
        block.SetColor("_Color", color);
        foreach (var renderer in Object.FindObjectsOfType<MeshRenderer>(true))
            if (renderer.sharedMaterial && renderer.sharedMaterial.name == "LightStrip") renderer.SetPropertyBlock(block);
    }

    static void Shoot(Camera camera, string path)
    {
        Canvas.ForceUpdateCanvases();
        var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
        camera.targetTexture = target;
        camera.Render();
        var previous = RenderTexture.active;
        RenderTexture.active = target;
        var image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
        image.Apply();
        RenderTexture.active = previous;
        camera.targetTexture = null;
        File.WriteAllBytes(path, image.EncodeToPNG());
        Object.DestroyImmediate(image);
        target.Release();
        Object.DestroyImmediate(target);
        Debug.Log("[PickupStormBlocker thumbnail] wrote " + Path.GetFullPath(path));
    }
}
