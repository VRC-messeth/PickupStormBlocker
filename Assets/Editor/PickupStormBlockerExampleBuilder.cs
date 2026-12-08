// DEV ONLY: lives in this repo's Assets/Editor, is not part of the published
// package. Menu: Tools > Pickup Storm Blocker > Dev - Build example scene
// Builds the example / promo scene from scratch and saves it into the package's
// Samples folder. Dress the scene by hand afterwards if you like; running this
// again starts over.
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UdonSharp;
using UdonSharpEditor;
using VRC.SDK3.Components;
using VRC.SDKBase;
using AfterDarkClub;
using AfterDarkClub.Demo;
using AfterDarkClub.PickupStormBlockerEditor;

public static class PickupStormBlockerExampleBuilder
{
    const string SampleDir = "Packages/vip.afterdarkclub.pickupstormblocker/Samples/ExampleScene";
    const string ScenePath = SampleDir + "/PickupStormBlockerExample.unity";
    const string ModelDir = SampleDir + "/Models";
    const string MaterialDir = SampleDir + "/Materials";
    const string QrPath = SampleDir + "/Textures/github-qr.png";
    const string WorldPrefab = "Packages/com.vrchat.worlds/Samples/UdonExampleScene/Prefabs/VRCWorld.prefab";
    const string MirrorPrefab = "Packages/com.vrchat.worlds/Samples/UdonExampleScene/Prefabs/VRCMirror.prefab";
    const string RepoUrl = "https://github.com/VRC-messeth/PickupStormBlocker";
    const string RepoShort = "github.com/VRC-messeth/PickupStormBlocker";

    const float DeskZ = 3f, StageZ = 6.8f, TableZ = 11f, WallTextZ = 14.8f;

    // 40 different props from Kenney's Food Kit (CC0), ten per table.
    static readonly string[] Props =
    {
        "burger", "burger-cheese-double", "hot-dog", "pizza", "taco", "fries", "corn-dog", "sandwich", "turkey", "whole-ham",
        "donut-sprinkles", "donut-chocolate", "cupcake", "cake-birthday", "croissant", "cookie-chocolate", "pancakes", "waffle", "ice-cream", "sundae",
        "apple", "banana", "watermelon", "pineapple", "strawberry", "pumpkin", "avocado", "cheese", "sushi-salmon", "rice-ball",
        "mug", "cup-coffee", "soda-can", "soda-bottle", "cocktail", "wine-red", "bottle-ketchup", "frying-pan", "popsicle", "lollypop",
    };

    [MenuItem("Tools/Pickup Storm Blocker/Dev - Build example scene", false, 2100)]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
        {
            EditorUtility.DisplayDialog("Pickup Storm Blocker", "Leave Play Mode and wait for scripts to finish compiling, then try again.", "OK");
            return;
        }
        if (File.Exists(ScenePath) && !EditorUtility.DisplayDialog("Pickup Storm Blocker",
                "The example scene already exists. Build it again from scratch? Anything you changed in it by hand is lost.", "Rebuild", "Cancel"))
            return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        AssetDatabase.Refresh();

        // The scene is rebuilt from nothing, which would also forget which
        // uploaded world it belongs to. Read that first and put it back below.
        string worldId = ReadWorldId();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Directory.CreateDirectory(MaterialDir);
        var notes = new List<string>();

        // ---- Light: flat and even, no sky visible, no shadows from the ceiling
        var sun = new GameObject("Directional Light").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        sun.shadows = LightShadows.None;
        sun.intensity = .8f;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.5f, .5f, .56f);

        var worldPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WorldPrefab);
        if (worldPrefab)
        {
            var world = (GameObject)PrefabUtility.InstantiatePrefab(worldPrefab);
            if (worldId != null && SetWorldId(world, worldId)) notes.Add("Kept the uploaded world's id.");
            else if (worldId != null) notes.Add("COULD NOT put the world id back: attach it by hand in the VRChat SDK panel.");
        }
        else notes.Add("VRCWorld prefab not found: add a VRC Scene Descriptor by hand.");

        // ---- Room: dark and closed, so text never sits on the sky -----------
        var wallMat = Lit("Wall", new Color(.06f, .06f, .09f));
        var boardMat = Lit("SignBoard", new Color(.02f, .02f, .03f));
        var tableMat = Lit("Table", new Color(.22f, .16f, .30f));
        var room = new GameObject("Room");
        Box("Floor", room.transform, new Vector3(0f, -.5f, 5f), new Vector3(21f, 1f, 21f), Lit("Floor", new Color(.10f, .10f, .13f)));
        Box("Ceiling", room.transform, new Vector3(0f, 7.75f, 5f), new Vector3(21f, .5f, 21f), wallMat);
        Box("Wall_Front", room.transform, new Vector3(0f, 3.75f, 15.25f), new Vector3(21f, 7.5f, .5f), wallMat);
        Box("Wall_Back", room.transform, new Vector3(0f, 3.75f, -5.25f), new Vector3(21f, 7.5f, .5f), wallMat);
        Box("Wall_Right", room.transform, new Vector3(10.25f, 3.75f, 5f), new Vector3(.5f, 7.5f, 21f), wallMat);
        Box("Wall_Left", room.transform, new Vector3(-10.25f, 3.75f, 5f), new Vector3(.5f, 7.5f, 21f), wallMat);

        // ---- Light strips (colored by StormDemoShow) ------------------------
        var stripMat = Unlit("LightStrip", new Color(.1f, .8f, 1f));
        var stripRoot = new GameObject("LightStrips");
        var strips = new List<Renderer>();
        foreach (float y in new[] { .06f, 7.42f })
        {
            strips.Add(Strip("Strip_Front", stripRoot.transform, new Vector3(0f, y, 14.94f), new Vector3(20f, .1f, .1f), stripMat));
            strips.Add(Strip("Strip_Back", stripRoot.transform, new Vector3(0f, y, -4.94f), new Vector3(20f, .1f, .1f), stripMat));
            strips.Add(Strip("Strip_Right", stripRoot.transform, new Vector3(9.94f, y, 5f), new Vector3(.1f, .1f, 20f), stripMat));
            strips.Add(Strip("Strip_Left", stripRoot.transform, new Vector3(-9.94f, y, 5f), new Vector3(.1f, .1f, 20f), stripMat));
        }

        // ---- The victim mannequin on its stage ------------------------------
        var mannequin = new GameObject("Mannequin");
        mannequin.transform.position = new Vector3(0f, 0f, StageZ);
        var skin = Lit("Mannequin", new Color(.78f, .78f, .82f));
        var faceDark = Unlit("MannequinFace", new Color(.03f, .03f, .05f));
        var eyeWhite = Unlit("MannequinEye", Color.white);
        Part(PrimitiveType.Cylinder, "Stage", mannequin.transform, new Vector3(0f, .1f, 0f), new Vector3(2.4f, .1f, 2.4f), tableMat, true);
        var rim = Part(PrimitiveType.Cylinder, "StageGlow", mannequin.transform, new Vector3(0f, .03f, 0f), new Vector3(2.7f, .03f, 2.7f), stripMat, false);
        strips.Add(rim.GetComponent<Renderer>());
        // Everything that shakes and jumps hangs under Figure. It faces the
        // desk (-Z).
        var figure = Pivot("Figure", mannequin.transform, Vector3.zero);
        Part(PrimitiveType.Cylinder, "Leg_L", figure, new Vector3(-.11f, .62f, 0f), new Vector3(.16f, .42f, .16f), skin, false);
        Part(PrimitiveType.Cylinder, "Leg_R", figure, new Vector3(.11f, .62f, 0f), new Vector3(.16f, .42f, .16f), skin, false);
        Part(PrimitiveType.Capsule, "Torso", figure, new Vector3(0f, 1.36f, 0f), new Vector3(.42f, .36f, .26f), skin, false);
        var shoulderL = Pivot("Shoulder_L", figure, new Vector3(-.27f, 1.6f, 0f));
        Part(PrimitiveType.Cylinder, "Arm", shoulderL, new Vector3(0f, -.3f, 0f), new Vector3(.1f, .3f, .1f), skin, false);
        Part(PrimitiveType.Sphere, "Hand", shoulderL, new Vector3(0f, -.63f, 0f), Vector3.one * .14f, skin, false);
        var shoulderR = Pivot("Shoulder_R", figure, new Vector3(.27f, 1.6f, 0f));
        Part(PrimitiveType.Cylinder, "Arm", shoulderR, new Vector3(0f, -.3f, 0f), new Vector3(.1f, .3f, .1f), skin, false);
        Part(PrimitiveType.Sphere, "Hand", shoulderR, new Vector3(0f, -.63f, 0f), Vector3.one * .14f, skin, false);
        var headPivot = Pivot("Head", figure, new Vector3(0f, 1.88f, 0f));
        Part(PrimitiveType.Sphere, "Skull", headPivot, Vector3.zero, new Vector3(.32f, .34f, .32f), skin, false);
        var eyeL = Part(PrimitiveType.Sphere, "Eye_L", headPivot, new Vector3(-.065f, .045f, -.14f), Vector3.one * .075f, eyeWhite, false).transform;
        var eyeR = Part(PrimitiveType.Sphere, "Eye_R", headPivot, new Vector3(.065f, .045f, -.14f), Vector3.one * .075f, eyeWhite, false).transform;
        Part(PrimitiveType.Sphere, "Pupil", eyeL, new Vector3(0f, 0f, -.38f), Vector3.one * .45f, faceDark, false);
        Part(PrimitiveType.Sphere, "Pupil", eyeR, new Vector3(0f, 0f, -.38f), Vector3.one * .45f, faceDark, false);
        var mouth = Part(PrimitiveType.Sphere, "Mouth", headPivot, new Vector3(0f, -.075f, -.15f), new Vector3(.1f, .04f, .03f), faceDark, false).transform;
        var headPoint = new GameObject("StormTarget_Head").transform;
        headPoint.SetParent(mannequin.transform, false);
        headPoint.localPosition = new Vector3(0f, 2.05f, 0f);
        // Speech bubble beside the head (the flame burns above it).
        var bubble = new GameObject("SpeechBubble");
        bubble.transform.SetParent(mannequin.transform, false);
        Box("BubbleBoard", bubble.transform, new Vector3(1.65f, 2.2f, StageZ + .03f), new Vector3(2.1f, .75f, .04f), Unlit("SpeechBubble", Color.white));
        var bubbleText = WorldText("BubbleText", bubble.transform, new Vector3(1.65f, 2.2f, StageZ), new Vector2(980f, 330f), .002f, 64, Color.black, "Just standing here.");
        bubbleText.horizontalOverflow = HorizontalWrapMode.Wrap;
        bubbleText.resizeTextForBestFit = true;
        bubbleText.resizeTextMinSize = 24;
        bubbleText.resizeTextMaxSize = 90;
        bubbleText.fontStyle = FontStyle.Bold;

        // ---- Tables with 40 different pickups -------------------------------
        var tables = new GameObject("Tables");
        var pickupRoot = new GameObject("Pickups");
        var syncs = new List<VRCObjectSync>();
        int missing = 0;
        for (int t = 0; t < 4; t++)
        {
            var tablePos = new Vector3(-6f + t * 4f, .45f, TableZ);
            Box("Table_" + t, tables.transform, tablePos, new Vector3(3.2f, .9f, 1.1f), tableMat);
            for (int k = 0; k < 10; k++)
            {
                string prop = Props[t * 10 + k];
                var spot = new Vector3(tablePos.x - 1.2f + (k % 5) * .6f, .9f, tablePos.z + (k < 5 ? -.25f : .25f));
                syncs.Add(MakePickup(prop, spot, pickupRoot.transform, ref missing).GetComponent<VRCObjectSync>());
            }
        }
        if (missing > 0) notes.Add(missing + " prop models were not found in " + ModelDir + "; grey cubes stand in for them.");

        // ---- Front wall: scoreboard, title, status --------------------------
        var signs = new GameObject("Signs");
        Box("TitleBoard", signs.transform, new Vector3(0f, 4.3f, 14.9f), new Vector3(13f, 1.9f, .1f), boardMat);
        Sign("Title", signs.transform, new Vector3(0f, 4.7f, WallTextZ), 0f, Color.white, .11f, "PICKUP STORM BLOCKER");
        Sign("Subtitle", signs.transform, new Vector3(0f, 3.85f, WallTextZ), 0f, new Color(.8f, .8f, .9f), .045f,
            "Stops item mover and item bomb attacks. Free for every VRChat world.\n" + RepoShort);

        Box("ScoreBoard", signs.transform, new Vector3(0f, 6.3f, 14.9f), new Vector3(13f, 1.5f, .1f), boardMat);
        var scoreText = WorldText("ScoreText", signs.transform, new Vector3(0f, 6.3f, WallTextZ), new Vector2(1300f, 150f), .01f, 44, new Color(.4f, 1f, .6f),
            "STORMS BLOCKED: 0      LET THROUGH: 0\nPress an attack button to test the guard");

        var status = new GameObject("StatusSigns");
        Box("StatusBoard", status.transform, new Vector3(0f, 2.55f, 14.9f), new Vector3(13f, 1.4f, .1f), boardMat);
        var statusPos = new Vector3(0f, 2.55f, WallTextZ);
        var idleSign = Sign("IdleSign", status.transform, statusPos, 0f, new Color(.5f, .9f, 1f), .04f,
            "The guard is ON.\nPress ATTACK THE MANNEQUIN. You can also poke him or throw food at him.");
        var guardOffSign = Sign("GuardOffSign", status.transform, statusPos, 0f, new Color(1f, .8f, .2f), .04f,
            "THE GUARD IS OFF.\nA storm now runs until you turn the guard on, or press the attack button again.");
        var stormSign = Sign("StormSign", status.transform, statusPos, 0f, new Color(1f, .2f, .2f), .045f, "PICKUP STORM IN PROGRESS\nThe guard is off. Turn it on, or press the attack button again to stop it.");
        var stormGuardedSign = Sign("StormGuardedSign", status.transform, statusPos, 0f, new Color(1f, .2f, .2f), .07f, "PICKUP STORM IN PROGRESS\nThe guard is on it.");
        var warmupSign = Sign("WarmupSign", status.transform, statusPos, 0f, new Color(.6f, .6f, .7f), .045f,
            "The guard is starting up.\nThe attack buttons work in a few seconds.");
        var locked = Sign("LockedSign", status.transform, statusPos, 0f, new Color(1f, .35f, .65f), .07f,
            "STORM BLOCKED\nEvery pickup is home and locked for 8 seconds.");
        var lockedSuspect = Sign("LockedSuspectSign", status.transform, statusPos, 0f, new Color(1f, .35f, .65f), .05f,
            "STORM BLOCKED\nOnly the attacker's objects are held back for 8 seconds.\nEveryone else can keep using the pickups.");
        guardOffSign.SetActive(false); stormSign.SetActive(false); stormGuardedSign.SetActive(false);
        warmupSign.SetActive(false); locked.SetActive(false); lockedSuspect.SetActive(false);

        // ---- Right wall: where to get it ------------------------------------
        var qrMat = QrMaterial(notes);
        // Someone facing this wall looks along +X: their left is +Z, so text
        // runs from +Z to -Z.
        var gitWall = new GameObject("GitHubWall");
        Box("GitHubBoard", gitWall.transform, new Vector3(9.95f, 3.1f, 5f), new Vector3(.1f, 5.3f, 7.4f), boardMat);
        strips.Add(Strip("GitHubFrame_Top", gitWall.transform, new Vector3(9.88f, 5.75f, 5f), new Vector3(.06f, .08f, 7.48f), stripMat));
        strips.Add(Strip("GitHubFrame_Bottom", gitWall.transform, new Vector3(9.88f, .45f, 5f), new Vector3(.06f, .08f, 7.48f), stripMat));
        strips.Add(Strip("GitHubFrame_Left", gitWall.transform, new Vector3(9.88f, 3.1f, 8.7f), new Vector3(.06f, 5.3f, .08f), stripMat));
        strips.Add(Strip("GitHubFrame_Right", gitWall.transform, new Vector3(9.88f, 3.1f, 1.3f), new Vector3(.06f, 5.3f, .08f), stripMat));
        Sign("GitHubKicker", gitWall.transform, new Vector3(9.85f, 5.3f, 5f), 90f, new Color(.5f, .9f, 1f), .035f, "FREE AND OPEN SOURCE");
        Sign("GitHubTitle", gitWall.transform, new Vector3(9.85f, 4.75f, 5f), 90f, Color.white, .062f, "GET THE PICKUP STORM BLOCKER");
        Box("GitHubQRFrame", gitWall.transform, new Vector3(9.9f, 2.85f, 6.85f), new Vector3(.04f, 2.75f, 2.75f), Unlit("QRFrame", Color.white));
        Panel("GitHubQR", gitWall.transform, new Vector3(9.87f, 2.85f, 6.85f), new Vector3(0f, 90f, 0f), new Vector2(2.6f, 2.6f), qrMat);
        LeftSign("GitHubPoints", gitWall.transform, new Vector3(9.85f, 2.85f, 5.2f), 90f, new Color(.92f, .92f, 1f), .034f,
            "+  One click to set up\n+  Nothing sent over the network\n+  Works in any world with pickups\n+  MIT license, free forever");
        Sign("GitHubUrl", gitWall.transform, new Vector3(9.85f, 1.15f, 5f), 90f, new Color(.5f, .9f, 1f), .042f, RepoShort);
        Sign("GitHubHint", gitWall.transform, new Vector3(9.85f, .75f, 5f), 90f, new Color(.6f, .6f, .7f), .026f,
            "Scan the code with your phone, or take a photo of this wall.");

        // ---- Near the desk: the same link, close up, with a field you can copy from
        var gitPanel = new GameObject("GitHubPanel");
        gitPanel.transform.position = new Vector3(5.6f, 0f, DeskZ + .4f);
        gitPanel.transform.rotation = Quaternion.Euler(0f, 35f, 0f);
        Local(Box("Board", null, Vector3.zero, new Vector3(1.7f, 2.3f, .08f), boardMat), gitPanel.transform, new Vector3(0f, 1.35f, .08f));
        var nearQr = GameObject.CreatePrimitive(PrimitiveType.Quad);
        nearQr.name = "QR";
        Object.DestroyImmediate(nearQr.GetComponent<Collider>());
        nearQr.GetComponent<MeshRenderer>().sharedMaterial = qrMat;
        nearQr.transform.localScale = new Vector3(1.1f, 1.1f, 1f);
        Local(nearQr, gitPanel.transform, new Vector3(0f, 1.75f, 0f));
        Local(Sign("Title", null, Vector3.zero, 0f, Color.white, .03f, "PICKUP STORM BLOCKER ON GITHUB"), gitPanel.transform, new Vector3(0f, 2.4f, 0f));
        Local(Sign("Hint", null, Vector3.zero, 0f, new Color(.8f, .8f, .9f), .018f,
            "Scan the code with your phone.\nOn desktop: click the address below, select it, and copy."), gitPanel.transform, new Vector3(0f, 1.03f, 0f));
        Local(CopyField(RepoUrl), gitPanel.transform, new Vector3(0f, .78f, 0f));
        gitPanel.SetActive(false);

        // ---- Mirror on the left wall (off until its button is pressed) ------
        GameObject mirror = null;
        var mirrorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MirrorPrefab);
        if (mirrorPrefab)
        {
            mirror = (GameObject)PrefabUtility.InstantiatePrefab(mirrorPrefab);
            mirror.name = "Mirror";
            mirror.transform.position = new Vector3(-9.8f, 2.3f, 4.5f);
            mirror.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
            mirror.transform.localScale = new Vector3(7f, 4.2f, 1f);
            mirror.SetActive(false);
        }
        else notes.Add("VRCMirror prefab not found: the MIRROR button does nothing.");

        // ---- The blocker ----------------------------------------------------
        var blockerGo = new GameObject("PickupStormBlocker");
        var blocker = blockerGo.AddUdonSharpComponent<PickupStormBlocker>();
        // Demo settings: quick to catch and a short lock, so visitors can try
        // again right away.
        blocker.lockSeconds = 8f;       // the default is 180
        blocker.warmupSeconds = 5f;     // the default is 30
        blocker.repeatMultiplier = 1f;  // no longer locks for repeats: visitors test again and again
        blocker.windowSeconds = .4f;    // the default is 1
        blocker.recentSeconds = .8f;    // the default is 1.2
        blocker.evalPeriod = .1f;       // the default is .25
        blocker.samplesPerFrame = 8;    // 40 objects, so each one is checked every 5 frames
        blocker.showWhileLocked = new GameObject[0];    // StormDemoShow picks the right sign
        UdonSharpEditorUtility.CopyProxyToUdon(blocker);
        string summary = PickupStormBlockerSetup.Bind(blocker);

        // Materials an older version of this builder made and no longer uses.
        foreach (var stale in new[] { "Button_SimulateAttack" })
            AssetDatabase.DeleteAsset(MaterialDir + "/" + stale + ".mat");

        // ---- Control desk ---------------------------------------------------
        var desk = new GameObject("ControlDesk");
        Box("Desk", desk.transform, new Vector3(0f, .5f, DeskZ), new Vector3(8.2f, 1f, .5f), tableMat);

        var attackMannequin = Button("Button_AttackMannequin", desk.transform, -3.5f, new Color(.95f, .15f, .2f), "ATTACK THE\nMANNEQUIN")
            .AddUdonSharpComponent<StormDemoAttack>();
        var attackSelf = Button("Button_AttackYourself", desk.transform, -2.1f, new Color(.6f, .1f, .15f), "ATTACK\nYOURSELF")
            .AddUdonSharpComponent<StormDemoAttack>();
        attackMannequin.blocker = blocker; attackMannequin.objects = syncs.ToArray(); attackMannequin.target = headPoint; attackMannequin.other = attackSelf;
        attackSelf.blocker = blocker; attackSelf.objects = syncs.ToArray(); attackSelf.targetSelf = true; attackSelf.other = attackMannequin;
        Finish(attackMannequin, Networking.SyncType.Manual, "Attack the mannequin");
        Finish(attackSelf, Networking.SyncType.Manual, "Attack yourself");

        var guardButton = Button("Button_Guard", desk.transform, -.7f, new Color(.2f, .75f, .95f), null);
        var guardOn = Sign("Label_GuardOn", guardButton.transform, new Vector3(-.7f, 1.55f, DeskZ), 0f, new Color(.4f, 1f, .6f), .018f, "GUARD\nIS ON");
        var guardOff = Sign("Label_GuardOff", guardButton.transform, new Vector3(-.7f, 1.55f, DeskZ), 0f, new Color(1f, .8f, .2f), .018f, "GUARD\nIS OFF");
        guardOff.SetActive(false);
        var toggle = guardButton.AddUdonSharpComponent<StormDemoGuardToggle>();
        toggle.blocker = blocker;
        toggle.showWhenOn = new[] { guardOn };
        toggle.showWhenOff = new[] { guardOff };
        Finish(toggle, Networking.SyncType.Manual, "Guard on / off");

        var modeButton = Button("Button_LockMode", desk.transform, .7f, new Color(.95f, .45f, .75f), null);
        var modeAll = Sign("Label_Everything", modeButton.transform, new Vector3(.7f, 1.55f, DeskZ), 0f, Color.white, .018f, "LOCKS:\nEVERYTHING");
        var modeSuspect = Sign("Label_SuspectOnly", modeButton.transform, new Vector3(.7f, 1.55f, DeskZ), 0f, new Color(1f, .6f, .85f), .018f, "LOCKS:\nATTACKER ONLY");
        modeSuspect.SetActive(false);
        var modeToggle = modeButton.AddUdonSharpComponent<StormDemoLockModeToggle>();
        modeToggle.blocker = blocker;
        modeToggle.showWhenEverything = new[] { modeAll };
        modeToggle.showWhenSuspectOnly = new[] { modeSuspect };
        Finish(modeToggle, Networking.SyncType.Manual, "Lock mode: everything / attacker only");

        var mirrorToggle = Button("Button_Mirror", desk.transform, 2.1f, new Color(.75f, .75f, .85f), "MIRROR")
            .AddUdonSharpComponent<StormDemoToggleObjects>();
        mirrorToggle.showWhenOn = mirror ? new[] { mirror } : new GameObject[0];
        mirrorToggle.hideWhenOn = new GameObject[0];
        Finish(mirrorToggle, Networking.SyncType.None, "Mirror on / off");

        var gitToggle = Button("Button_GitHub", desk.transform, 3.5f, new Color(.95f, .95f, .95f), "GET IT ON\nGITHUB")
            .AddUdonSharpComponent<StormDemoToggleObjects>();
        gitToggle.showWhenOn = new[] { gitPanel };
        gitToggle.hideWhenOn = new GameObject[0];
        Finish(gitToggle, Networking.SyncType.None, "Show the GitHub link");

        var act = mannequin.AddUdonSharpComponent<StormDemoMannequin>();
        act.blocker = blocker; act.attackOnMe = attackMannequin; act.attackOnPlayer = attackSelf;
        act.body = figure; act.head = headPivot; act.armLeft = shoulderL; act.armRight = shoulderR;
        act.eyeLeft = eyeL; act.eyeRight = eyeR; act.mouth = mouth;
        act.bubble = bubble; act.bubbleText = bubbleText;
        var hitBox = mannequin.AddComponent<CapsuleCollider>();
        hitBox.center = new Vector3(0f, 1.15f, 0f);
        hitBox.height = 1.9f;
        hitBox.radius = .3f;
        Finish(act, Networking.SyncType.Manual, "Poke");

        // ---- Lights, signs and scoreboard driver ----------------------------
        var show = new GameObject("DemoShow").AddUdonSharpComponent<StormDemoShow>();
        show.blocker = blocker;
        show.attacks = new[] { attackMannequin, attackSelf };
        show.strips = strips.ToArray();
        show.idleSign = idleSign; show.guardOffSign = guardOffSign; show.stormSign = stormSign;
        show.stormGuardedSign = stormGuardedSign; show.warmupSign = warmupSign;
        show.lockedSign = locked; show.lockedSuspectSign = lockedSuspect;
        show.scoreboard = scoreText;
        show.confetti = Confetti();
        Finish(show, Networking.SyncType.None, null);

        bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        string report = (saved ? "Example scene saved to\n" + ScenePath : "COULD NOT SAVE the scene to\n" + ScenePath) + "\n\n" + summary;
        foreach (var note in notes) report += "\n\nNOTE: " + note;
        EditorUtility.DisplayDialog("Pickup Storm Blocker", report, "OK");
    }

    // ---- Helpers ------------------------------------------------------------

    const string WorldIdNote = "Assets/LocalOnly/world_id.txt";    // local, not in git

    /// <summary>The id of the uploaded world this scene belongs to: from the
    /// scene file as it is now, else from a local note written the last time
    /// one was found. Null when there is none.</summary>
    static string ReadWorldId()
    {
        string id = null;
        if (File.Exists(ScenePath))
        {
            var match = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(ScenePath), "wrld_[0-9a-fA-F-]{36}");
            if (match.Success) id = match.Value;
        }
        if (id != null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(WorldIdNote));
            File.WriteAllText(WorldIdNote, id);
        }
        else if (File.Exists(WorldIdNote))
        {
            var match = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(WorldIdNote), "wrld_[0-9a-fA-F-]{36}");
            if (match.Success) id = match.Value;
        }
        return id;
    }

    /// <summary>Writes the id into the VRChat pipeline component under root (the
    /// one the SDK's "attach" button fills in).</summary>
    public static bool SetWorldId(GameObject root, string id)
    {
        foreach (var component in root.GetComponentsInChildren<Component>(true))
        {
            if (component == null || component.GetType().Name != "PipelineManager") continue;
            var serialized = new SerializedObject(component);
            var property = serialized.FindProperty("blueprintId");
            if (property == null) return false;
            property.stringValue = id;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            return true;
        }
        return false;
    }

    static void Finish(UdonSharpBehaviour behaviour, Networking.SyncType sync, string interactText)
    {
        UdonSharpEditorUtility.CopyProxyToUdon(behaviour);
        var backing = UdonSharpEditorUtility.GetBackingUdonBehaviour(behaviour);
        if (!backing) return;
        backing.SyncMethod = sync;
        if (interactText != null) backing.InteractionText = interactText;
        EditorUtility.SetDirty(backing);
    }

    static GameObject Local(GameObject go, Transform parent, Vector3 localPosition)
    {
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localRotation = Quaternion.identity;
        return go;
    }

    /// <summary>An empty root with the pickup components, and the model as its
    /// child, scaled so its largest side is 30 cm and standing on the given
    /// spot.</summary>
    static GameObject MakePickup(string prop, Vector3 spot, Transform parent, ref int missing)
    {
        var go = new GameObject("Pickup_" + prop);
        go.transform.SetParent(parent);
        go.transform.position = spot;

        GameObject visual;
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelDir + "/" + prop + ".fbx");
        if (model) visual = (GameObject)PrefabUtility.InstantiatePrefab(model);
        else { visual = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(visual.GetComponent<Collider>()); missing++; }
        visual.name = "Visual";
        visual.transform.SetParent(go.transform);
        visual.transform.localPosition = Vector3.zero;

        Bounds b = RendererBounds(visual, spot);
        float largest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
        if (largest > 1e-4f) visual.transform.localScale *= .3f / largest;
        b = RendererBounds(visual, spot);
        visual.transform.position += new Vector3(spot.x - b.center.x, spot.y - b.min.y, spot.z - b.center.z);
        b = RendererBounds(visual, spot);

        var box = go.AddComponent<BoxCollider>();
        box.center = b.center - spot;
        box.size = Vector3.Max(b.size, Vector3.one * .08f);
        var body = go.AddComponent<Rigidbody>();
        body.isKinematic = false;       // real physics props: they rest on the tables and shove each other in a storm
        body.useGravity = true;
        body.mass = .3f;
        go.AddComponent<VRCPickup>();
        go.AddComponent<VRCObjectSync>();
        return go;
    }

    static Bounds RendererBounds(GameObject root, Vector3 fallbackCenter)
    {
        var renderers = root.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(fallbackCenter, Vector3.one * .3f);
        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        return b;
    }

    static GameObject Box(string name, Transform parent, Vector3 position, Vector3 size, Material material)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        if (parent) go.transform.SetParent(parent);
        go.transform.position = position;
        go.transform.localScale = size;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
        return go;
    }

    static Renderer Strip(string name, Transform parent, Vector3 position, Vector3 size, Material material)
    {
        var go = Box(name, parent, position, size, material);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return renderer;
    }

    static ParticleSystem Confetti()
    {
        var go = new GameObject("Confetti");
        go.transform.position = new Vector3(0f, 7.2f, StageZ);
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);      // emit downwards
        var system = go.AddComponent<ParticleSystem>();
        var main = system.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.5f, 2.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(.06f, .14f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, .3f, .65f), new Color(.2f, .9f, 1f));
        main.gravityModifier = .35f;
        main.maxParticles = 600;
        var emission = system.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 220), new ParticleSystem.Burst(.25f, 160), new ParticleSystem.Burst(.5f, 120) });
        var shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(9f, 9f, .2f);
        var spin = system.rotationOverLifetime;
        spin.enabled = true;
        spin.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Particle.mat");
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return system;
    }

    static GameObject LeftSign(string name, Transform parent, Vector3 position, float yaw, Color color, float characterSize, string text)
    {
        var go = Sign(name, parent, position, yaw, color, characterSize, text);
        var mesh = go.GetComponent<TextMesh>();
        mesh.anchor = TextAnchor.MiddleLeft;
        mesh.alignment = TextAlignment.Left;
        mesh.lineSpacing = 1.35f;
        return go;
    }

    static Transform Pivot(string name, Transform parent, Vector3 localPosition)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = localPosition;
        return t;
    }

    static GameObject Part(PrimitiveType type, string name, Transform parent, Vector3 localPosition, Vector3 scale, Material material, bool keepCollider)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localScale = scale;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
        return go;
    }

    /// <summary>A one-sided quad with no collider. With no rotation it is
    /// visible to someone looking along +Z.</summary>
    static void Panel(string name, Transform parent, Vector3 position, Vector3 euler, Vector2 size, Material material)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent);
        go.transform.position = position;
        go.transform.rotation = Quaternion.Euler(euler);
        go.transform.localScale = new Vector3(size.x, size.y, 1f);
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    /// <summary>A pressable block on the desk with an optional label above
    /// it.</summary>
    static GameObject Button(string name, Transform parent, float x, Color color, string label)
    {
        var go = Box(name, parent, new Vector3(x, 1.12f, DeskZ), new Vector3(.45f, .24f, .45f), Lit(name, color));
        if (label != null) Sign("Label", go.transform, new Vector3(x, 1.55f, DeskZ), 0f, Color.white, .018f, label);
        return go;
    }

    /// <summary>3D text. With yaw 0 it reads correctly for someone looking
    /// along +Z.</summary>
    static GameObject Sign(string name, Transform parent, Vector3 position, float yaw, Color color, float characterSize, string text)
    {
        var go = new GameObject(name);
        go.transform.position = position;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        if (parent) go.transform.SetParent(parent, true);
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var mesh = go.AddComponent<TextMesh>();
        mesh.text = text;
        mesh.font = font;
        mesh.fontSize = 64;
        mesh.characterSize = characterSize;
        mesh.anchor = TextAnchor.MiddleCenter;
        mesh.alignment = TextAlignment.Center;
        mesh.color = color;
        if (font) go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        return go;
    }

    /// <summary>UI text on a world canvas. Udon can change this text at runtime
    /// (it cannot change 3D text).</summary>
    static Text WorldText(string name, Transform parent, Vector3 position, Vector2 pixels, float scale, int fontSize, Color color, string text)
    {
        var canvasGo = new GameObject(name, typeof(Canvas));
        canvasGo.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        var rect = canvasGo.GetComponent<RectTransform>();
        rect.sizeDelta = pixels;
        rect.position = position;
        rect.localScale = Vector3.one * scale;
        if (parent) canvasGo.transform.SetParent(parent, true);
        var textGo = new GameObject("Text", typeof(Text));
        textGo.transform.SetParent(canvasGo.transform, false);
        var textRect = textGo.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero; textRect.anchorMax = Vector2.one; textRect.offsetMin = Vector2.zero; textRect.offsetMax = Vector2.zero;
        var label = textGo.GetComponent<Text>();
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = fontSize;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = color;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;
        label.text = text;
        return label;
    }

    /// <summary>A read-only input field holding the address, so desktop players
    /// can select and copy it.</summary>
    static GameObject CopyField(string url)
    {
        var canvasGo = new GameObject("CopyField", typeof(Canvas), typeof(GraphicRaycaster), typeof(VRCUiShape));
        canvasGo.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        var rect = canvasGo.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(760f, 70f);
        rect.localScale = Vector3.one * .002f;

        var fieldGo = new GameObject("Field", typeof(Image), typeof(InputField));
        fieldGo.transform.SetParent(canvasGo.transform, false);
        var fieldRect = fieldGo.GetComponent<RectTransform>();
        fieldRect.anchorMin = Vector2.zero; fieldRect.anchorMax = Vector2.one; fieldRect.offsetMin = Vector2.zero; fieldRect.offsetMax = Vector2.zero;
        fieldGo.GetComponent<Image>().color = new Color(.92f, .94f, 1f);

        var textGo = new GameObject("Text", typeof(Text));
        textGo.transform.SetParent(fieldGo.transform, false);
        var textRect = textGo.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero; textRect.anchorMax = Vector2.one; textRect.offsetMin = new Vector2(12f, 4f); textRect.offsetMax = new Vector2(-12f, -4f);
        var label = textGo.GetComponent<Text>();
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 30;
        label.alignment = TextAnchor.MiddleLeft;
        label.color = Color.black;
        label.supportRichText = false;

        var field = fieldGo.GetComponent<InputField>();
        field.textComponent = label;
        field.text = url;
        field.readOnly = true;
        return canvasGo;
    }

    static Material QrMaterial(List<string> notes)
    {
        var importer = AssetImporter.GetAtPath(QrPath) as TextureImporter;
        if (importer == null)
        {
            notes.Add("QR code image not found at " + QrPath + "; the QR panels are plain white.");
            return Unlit("GitHubQR_Missing", Color.white);
        }
        importer.filterMode = FilterMode.Point;
        importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        var material = new Material(Shader.Find("Unlit/Texture"));
        material.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(QrPath);
        return SaveMaterial("GitHubQR", material);
    }

    static Material Lit(string name, Color color)
    {
        return SaveMaterial(name, new Material(Shader.Find("Standard")) { color = color });
    }

    static Material Unlit(string name, Color color)
    {
        return SaveMaterial(name, new Material(Shader.Find("Unlit/Color")) { color = color });
    }

    static Material SaveMaterial(string name, Material material)
    {
        string path = MaterialDir + "/" + name + ".mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing)
        {
            existing.shader = material.shader;
            existing.CopyPropertiesFromMaterial(material);
            EditorUtility.SetDirty(existing);
            return existing;
        }
        AssetDatabase.CreateAsset(material, path);
        return material;
    }
}
