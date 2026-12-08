// Minimal stand-ins for the Unity, UdonSharp and VRChat types the guard
// uses, so Runtime/PickupStormBlocker.cs compiles and runs as plain .NET.
// They model only what the guard reads and writes: transforms with a
// parent, ownership, pickups, respawn and a clock. They are not a VRChat
// client: network delay, late joiners and real physics are not modeled.
using System;
using System.Collections.Generic;

namespace UnityEngine
{
    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 zero => new Vector3(0, 0, 0);
        public float sqrMagnitude => x * x + y * y + z * z;
        public float magnitude => (float)Math.Sqrt(sqrMagnitude);
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator -(Vector3 a) => new Vector3(-a.x, -a.y, -a.z);
        public static Vector3 operator *(Vector3 a, float d) => new Vector3(a.x * d, a.y * d, a.z * d);
        public static Vector3 operator *(float d, Vector3 a) => a * d;
        public static Vector3 operator /(Vector3 a, float d) => new Vector3(a.x / d, a.y / d, a.z / d);
        public override string ToString() => "(" + x.ToString("0.00") + ", " + y.ToString("0.00") + ", " + z.ToString("0.00") + ")";
    }

    public struct Quaternion
    {
        public float x, y, z, w;
        public Quaternion(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Quaternion identity => new Quaternion(0, 0, 0, 1);
        public static Quaternion AngleAxisY(float degrees)
        {
            double h = degrees * Math.PI / 360.0;
            return new Quaternion(0, (float)Math.Sin(h), 0, (float)Math.Cos(h));
        }
        public Quaternion Inverse() => new Quaternion(-x, -y, -z, w);
        public static Vector3 operator *(Quaternion q, Vector3 v)
        {
            // v' = v + 2w(q x v) + 2 q x (q x v)
            Vector3 u = new Vector3(q.x, q.y, q.z);
            Vector3 t = Cross(u, v) * 2f;
            return v + t * q.w + Cross(u, t);
        }
        private static Vector3 Cross(Vector3 a, Vector3 b) =>
            new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
    }

    public static class Mathf
    {
        public static float Max(float a, float b) => a > b ? a : b;
        public static int Max(int a, int b) => a > b ? a : b;
        public static float Min(float a, float b) => a < b ? a : b;
        public static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;
        public static int FloorToInt(float f) => (int)Math.Floor(f);
        public static int CeilToInt(float f) => (int)Math.Ceiling(f);
    }

    public static class Time { public static float time; }

    public static class Random
    {
        public static float Fixed;
        public static float value => Fixed;
    }

    public static class Debug
    {
        public static readonly List<string> Lines = new List<string>();
        public static void Log(object o) => Lines.Add(o == null ? "null" : o.ToString());
        public static void LogError(object o) => Lines.Add("ERROR " + o);
    }

    public class Object { }

    public class Component : Object
    {
        public GameObject gameObject;
        public Transform transform => gameObject.transform;
    }

    public class GameObject : Object
    {
        public readonly Transform transform;
        public bool activeSelf = true;
        public string name;
        public GameObject(string name)
        {
            this.name = name;
            transform = new Transform(this);
        }
        public bool activeInHierarchy
        {
            get
            {
                for (Transform t = transform; t != null; t = t.parent) if (!t.go.activeSelf) return false;
                return true;
            }
        }
        public void SetActive(bool on) => activeSelf = on;
    }

    public class Transform : Object
    {
        internal readonly GameObject go;
        public Transform parent;
        public Vector3 localPosition;
        public Quaternion localRotation = Quaternion.identity;
        public Transform(GameObject go) { this.go = go; }
        public GameObject gameObject => go;
        public Quaternion WorldRotation()
        {
            // Only rotations about Y are used by the tests, so the angles add.
            Quaternion q = localRotation;
            for (Transform p = parent; p != null; p = p.parent) q = Mul(p.localRotation, q);
            return q;
        }
        private static Quaternion Mul(Quaternion a, Quaternion b) => new Quaternion(
            a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y,
            a.w * b.y - a.x * b.z + a.y * b.w + a.z * b.x,
            a.w * b.z + a.x * b.y - a.y * b.x + a.z * b.w,
            a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z);
        public Vector3 TransformPoint(Vector3 local)
        {
            Vector3 p = localRotation * local + localPosition;
            return parent != null ? parent.TransformPoint(p) : p;
        }
        public Vector3 InverseTransformPoint(Vector3 world)
        {
            Vector3 p = parent != null ? parent.InverseTransformPoint(world) : world;
            return localRotation.Inverse() * (p - localPosition);
        }
        public Vector3 position
        {
            get => parent != null ? parent.TransformPoint(localPosition) : localPosition;
            set => localPosition = parent != null ? parent.InverseTransformPoint(value) : value;
        }
    }

    public class Behaviour : Component { }
    public class MonoBehaviour : Behaviour { }

    public class Rigidbody : Component
    {
        public bool isKinematic;
        public Vector3 velocity, angularVelocity;
    }

    [AttributeUsage(AttributeTargets.Field)] public class HeaderAttribute : Attribute { public HeaderAttribute(string s) { } }
    [AttributeUsage(AttributeTargets.Field)] public class TooltipAttribute : Attribute { public TooltipAttribute(string s) { } }
    [AttributeUsage(AttributeTargets.Field)] public class RangeAttribute : Attribute { public RangeAttribute(float a, float b) { } }
    [AttributeUsage(AttributeTargets.Field)] public class HideInInspector : Attribute { }
}

namespace UnityEngine.UI
{
    public class Text : Component { public string text = ""; }
}

namespace UdonSharp
{
    public enum BehaviourSyncMode { Any, None, Continuous, Manual, NoVariableSync }
    [AttributeUsage(AttributeTargets.Class)]
    public class UdonBehaviourSyncModeAttribute : Attribute { public UdonBehaviourSyncModeAttribute(BehaviourSyncMode m) { } }

    public class UdonSharpBehaviour : UnityEngine.MonoBehaviour
    {
        public virtual void PostLateUpdate() { }
    }
}

namespace VRC.Udon
{
    public class UdonBehaviour : UnityEngine.Component
    {
        public readonly List<string> Events = new List<string>();
        public Action<string> OnEvent;
        public void SendCustomEvent(string name) { Events.Add(name); OnEvent?.Invoke(name); }
    }
}

namespace VRC.SDKBase
{
    using UnityEngine;

    public class VRCPlayerApi
    {
        public int playerId;
        public string displayName;
        public Vector3 position;
        public Vector3 GetPosition() => position;
        public static int GetPlayerCount() => Networking.Players.Count;
        public static VRCPlayerApi[] GetPlayers(VRCPlayerApi[] into)
        {
            for (int i = 0; i < into.Length && i < Networking.Players.Count; i++) into[i] = Networking.Players[i];
            return into;
        }
    }

    public static class Utilities
    {
        public static bool IsValid(object o) => o != null;
    }

    /// <summary>The simulated network: players, owners, and a log of the
    /// calls the guard makes.</summary>
    public static class Networking
    {
        public static readonly List<VRCPlayerApi> Players = new List<VRCPlayerApi>();
        public static readonly Dictionary<GameObject, VRCPlayerApi> Owners = new Dictionary<GameObject, VRCPlayerApi>();
        public static readonly List<string> Calls = new List<string>();
        public static VRCPlayerApi LocalPlayer;
        public static VRCPlayerApi DefaultOwner;

        public static void Reset()
        {
            Players.Clear(); Owners.Clear(); Calls.Clear();
            LocalPlayer = null; DefaultOwner = null;
        }

        public static VRCPlayerApi GetOwner(GameObject go)
        {
            return Owners.TryGetValue(go, out VRCPlayerApi o) ? o : DefaultOwner;
        }

        public static bool IsOwner(GameObject go) => GetOwner(go) == LocalPlayer;

        public static void SetOwner(VRCPlayerApi player, GameObject go)
        {
            Calls.Add("SetOwner " + go.name + " " + player.playerId);
            Owners[go] = player;
        }
    }

    public class VRC_Pickup : Component
    {
        public bool pickupable = true;
        public VRCPlayerApi currentPlayer;
        public bool IsHeld => currentPlayer != null;
        public void Drop()
        {
            Networking.Calls.Add("Drop " + gameObject.name);
            currentPlayer = null;
        }
    }
}

namespace VRC.SDK3.Components
{
    using UnityEngine;
    using VRC.SDKBase;

    public class VRCObjectSync : Component
    {
        public Vector3 spawnLocalPosition;
        public void Respawn()
        {
            Networking.Calls.Add("Respawn " + gameObject.name);
            transform.localPosition = spawnLocalPosition;
        }
    }
}
