// Was Kameramann, Helmsicht und Tempobild außer den Rechenhilfen (../fahrertest/Mathe.cs) von Unity brauchen
using System;
using System.Collections.Generic;

namespace UnityEngine
{
    public class Camera : Component { public float fieldOfView = 60, nearClipPlane = .1f, aspect = 16 / 9f; }
    public static class Time { public static float time, deltaTime = 1 / 60f; public static int frameCount; }
    public static class PlayerPrefs { public static float GetFloat(string k, float s = 0) => s; public static void SetFloat(string k, float w) { } public static void DeleteKey(string k) { } }
    public class GameObject : Object { public Transform transform = new(); public GameObject(string n = null) { } public T AddComponent<T>() where T : new() => new(); }
    public class ScriptableObject : Object { public static T CreateInstance<T>() where T : new() => new(); }
    public partial struct Color { public static Color white => new(1, 1, 1); public static Color black => new(0, 0, 0); public static Color Lerp(Color a, Color b, float t) => new(a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t); }
}
namespace UnityEngine.Rendering
{
    public class VolumeParameter<T> { public T value; public void Override(T w) => value = w; }
    public class VolumeComponent { public bool active = true; }
    public class VolumeProfile { public T Add<T>() where T : new() => new(); }
    public class Volume { public bool isGlobal; public float priority, weight; public VolumeProfile profile; }
}
namespace UnityEngine.Rendering.HighDefinition
{
    public enum CameraClampMode { None, Rotation } public enum DepthOfFieldMode { Manual }
    public class MotionBlur : VolumeComponent { public VolumeParameter<float> intensity = new(), maximumVelocity = new(), cameraRotationVelocityClamp = new(); public VolumeParameter<bool> cameraMotionBlur = new(); public VolumeParameter<CameraClampMode> specialCameraClampMode = new(); }
    public class Vignette : VolumeComponent { public VolumeParameter<float> intensity = new(), smoothness = new(); }
    public class ChromaticAberration : VolumeComponent { public VolumeParameter<float> intensity = new(); }
    public class DepthOfField : VolumeComponent { public VolumeParameter<DepthOfFieldMode> focusMode = new(); public VolumeParameter<float> nearFocusStart = new(), nearFocusEnd = new(), farFocusStart = new(), farFocusEnd = new(); }
    public class ColorAdjustments : VolumeComponent { public VolumeParameter<Color> colorFilter = new(); }
}
namespace Mx { public enum Blick { Bike, Motor, Auspuff, Kette, Fahrwerk, Reifen, Bremse, Lenker, Schutz, Fahrer } }
