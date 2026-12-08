// DEV ONLY: lives in this repo's Assets/Editor, is not part of the published
// package. Menu: Tools > Pickup Storm Blocker > Dev - Record the demo clip
// One click: enters Play Mode in the example scene, plays a fixed sequence
// (guard off, storm on the mannequin, guard back on, block), films it from a
// fixed camera at a fixed frame rate, leaves Play Mode and writes
//   Recordings/demo.mp4      the clip
//   docs/media/demo.gif      the README's GIF (through Tools/make_gif.py)
// Other editor scripts can film their own take with Record(name, makeGif).
// Needs ffmpeg and python on PATH. The frames stay in Recordings/demo_frames.
using System.Diagnostics;
using System.IO;
using UnityEngine;
using UnityEditor;
using VRC.Udon;
using Debug = UnityEngine.Debug;

[InitializeOnLoad]
public static class PickupStormBlockerDemoRecorder
{
    const string Flag = "PickupStormBlocker.RecordDemo";
    const string NameKey = "PickupStormBlocker.RecordName";
    const string GifKey = "PickupStormBlocker.RecordGif";
    const int Width = 1280, Height = 720, Fps = 30;

    // Where the camera stands and what it looks at: just past the desk, off to
    // the left, so the
    // storm above the mannequin does not cover the status sign on the far wall.
    static readonly Vector3 CameraPosition = new Vector3(-2.6f, 2.4f, 1.2f);
    static readonly Vector3 CameraTarget = new Vector3(0f, 3f, 6.8f);
    const float FieldOfView = 60f;

    // The sequence, in seconds after filming starts.
    const float GuardOffAt = 1f, AttackAt = 2f, GuardOnAt = 6.5f, EndAt = 12.5f;

    /// <summary>Called once, in Play Mode, right before the first frame is
    /// filmed: a place for another editor script to dress the scene for a
    /// take.</summary>
    public static System.Action BeforeFilming;

    static string TakeName { get { return SessionState.GetString(NameKey, "demo"); } }
    static string FrameDir { get { return "Recordings/" + TakeName + "_frames"; } }
    static string ClipPath { get { return "Recordings/" + TakeName + ".mp4"; } }

    static UdonBehaviour _guard, _guardButton, _attackButton;
    static Camera _camera;
    static RenderTexture _target;
    static Texture2D _frame;
    static float _start = -1f, _waitSince = -1f;
    static int _lastFrame = -1, _written, _step;

    static PickupStormBlockerDemoRecorder()
    {
        EditorApplication.playModeStateChanged += OnPlayMode;
    }

    [MenuItem("Tools/Pickup Storm Blocker/Dev - Record the demo clip", false, 2102)]
    static void RecordDemo() { Record("demo", true); }

    /// <summary>Film a take into Recordings/[name].mp4. With makeGif, also
    /// write the README's GIF.</summary>
    public static void Record(string name, bool makeGif)
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Record the demo clip", "Leave Play Mode first.", "OK");
            return;
        }
        if (!Object.FindObjectOfType<AfterDarkClub.Demo.StormDemoMannequin>())
        {
            EditorUtility.DisplayDialog("Record the demo clip", "Open the example scene first (or run Dev - Build example scene).", "OK");
            return;
        }
        SessionState.SetString(NameKey, name);
        SessionState.SetBool(GifKey, makeGif);
        SessionState.SetBool(Flag, true);
        EditorApplication.EnterPlaymode();
    }

    static void OnPlayMode(PlayModeStateChange change)
    {
        if (!SessionState.GetBool(Flag, false)) return;
        if (change == PlayModeStateChange.EnteredPlayMode)
        {
            _start = -1f; _waitSince = -1f; _lastFrame = -1; _written = 0; _step = 0;
            _guard = _guardButton = _attackButton = null;
            EditorApplication.update += Tick;
        }
        else if (change == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.SetBool(Flag, false);
        }
    }

    static void Tick()
    {
        if (!EditorApplication.isPlaying) { EditorApplication.update -= Tick; return; }
        if (_guard == null && !Find()) return;

        if (_start < 0f)
        {
            // Wait out the guard's join warmup, plus a moment for the scene to
            // settle.
            if (_waitSince < 0f) _waitSince = Time.time;
            float armedAt = _guard.GetProgramVariable("_armedAt") is float a ? a : 0f;
            if (Time.time < armedAt + .5f && Time.time - _waitSince < 60f) return;
            Begin();
        }

        if (Time.frameCount == _lastFrame) return;      // one picture per game frame
        _lastFrame = Time.frameCount;
        float t = Time.time - _start;

        if (_step == 0 && t >= GuardOffAt) { _step = 1; if (GuardOn()) _guardButton.SendCustomEvent("_interact"); }
        if (_step == 1 && t >= AttackAt) { _step = 2; _attackButton.SendCustomEvent("_interact"); }
        if (_step == 2 && t >= GuardOnAt) { _step = 3; if (!GuardOn()) _guardButton.SendCustomEvent("_interact"); }

        Capture();
        if (t >= EndAt) Finish();
    }

    static bool GuardOn() { return !(_guard.GetProgramVariable("guardEnabled") is bool on) || on; }

    static bool Find()
    {
        foreach (var ub in Object.FindObjectsOfType<UdonBehaviour>(true))
        {
            if (ub.programSource == null) continue;
            string program = ub.programSource.name;
            if (program == "PickupStormBlocker") _guard = ub;
            else if (program == "StormDemoGuardToggle") _guardButton = ub;
            else if (program == "StormDemoAttack" && ub.gameObject.name == "Button_AttackMannequin") _attackButton = ub;
        }
        if (_guard != null && _guardButton != null && _attackButton != null) return true;
        Debug.LogError("[PickupStormBlocker recorder] this scene has no blocker, guard button or mannequin attack button. Nothing recorded.");
        _guard = null;
        Abort();
        return false;
    }

    static void Begin()
    {
        if (Directory.Exists(FrameDir)) Directory.Delete(FrameDir, true);
        Directory.CreateDirectory(FrameDir);

        // Only in the local filming copy of the scene; not part of the picture.
        var post = GameObject.Find("FilmingPost");
        if (post) post.SetActive(false);
        if (BeforeFilming != null) BeforeFilming();

        var go = new GameObject("DemoRecorderCamera");
        go.transform.position = CameraPosition;
        go.transform.LookAt(CameraTarget);
        _camera = go.AddComponent<Camera>();
        _camera.enabled = false;        // rendered by hand, once per frame
        _camera.fieldOfView = FieldOfView;
        _camera.nearClipPlane = .05f;
        _camera.farClipPlane = 200f;
        _camera.clearFlags = CameraClearFlags.SolidColor;
        _camera.backgroundColor = Color.black;
        _camera.allowHDR = false;
        _target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        _camera.targetTexture = _target;
        _frame = new Texture2D(Width, Height, TextureFormat.RGB24, false);

        Time.captureFramerate = Fps;    // game time now advances exactly 1/30 s per frame
        _start = Time.time;
        Debug.Log("[PickupStormBlocker recorder] filming " + EndAt + " s at " + Fps + " frames a second. Leave Unity alone until it leaves Play Mode.");
    }

    static void Capture()
    {
        _camera.Render();
        var previous = RenderTexture.active;
        RenderTexture.active = _target;
        _frame.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
        RenderTexture.active = previous;
        File.WriteAllBytes(FrameDir + "/" + _written.ToString("0000") + ".png", _frame.EncodeToPNG());
        _written++;
    }

    static void Finish()
    {
        int frames = _written;
        Abort();
        Debug.Log("[PickupStormBlocker recorder] " + frames + " frames in " + FrameDir + ". Encoding...");
        Directory.CreateDirectory("docs/media");
        bool clip = Run("ffmpeg", "-hide_banner -loglevel error -y -framerate " + Fps + " -i \"" + FrameDir + "/%04d.png\" " +
                                  "-c:v libx264 -crf 16 -pix_fmt yuv420p \"" + ClipPath + "\"");
        bool gif = clip && SessionState.GetBool(GifKey, true) && Run("python", "Tools/make_gif.py \"" + ClipPath + "\" --start " + (AttackAt - .5f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) +
                                         " --end " + (EndAt - 1f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
        Debug.Log("[PickupStormBlocker recorder] clip: " + (clip ? ClipPath : "FAILED (the frames are still there)") +
                  "; GIF: " + (gif ? "docs/media/demo.gif" : "not made"));
    }

    static void Abort()
    {
        EditorApplication.update -= Tick;
        Time.captureFramerate = 0;
        if (_camera) Object.Destroy(_camera.gameObject);
        if (_target) { _target.Release(); Object.Destroy(_target); }
        if (_frame) Object.Destroy(_frame);
        _camera = null; _target = null; _frame = null;
        _start = -1f;
        EditorApplication.ExitPlaymode();
    }

    static bool Run(string exe, string arguments)
    {
        try
        {
            var info = new ProcessStartInfo(exe, arguments)
            {
                WorkingDirectory = Directory.GetCurrentDirectory(),
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true,
            };
            using (var process = Process.Start(info))
            {
                string output = process.StandardOutput.ReadToEnd();
                string error = process.StandardError.ReadToEnd();
                process.WaitForExit();
                if (output.Trim() != "") Debug.Log("[PickupStormBlocker recorder] " + exe + ": " + output.Trim());
                if (process.ExitCode == 0) return true;
                Debug.LogError("[PickupStormBlocker recorder] " + exe + " failed (" + process.ExitCode + "): " + error.Trim());
                return false;
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError("[PickupStormBlocker recorder] could not start " + exe + ": " + e.Message);
            return false;
        }
    }
}
