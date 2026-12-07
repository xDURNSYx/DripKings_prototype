#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DripKings.EditorTools
{
    /// <summary>
    /// The coast run's grade. Kept in code so the profile is reproducible and reviewable:
    /// the scene generator calls <see cref="EnsureProfile"/> and hangs a global Volume off it.
    /// </summary>
    public static class PcbLook
    {
        private const string ProfilePath = "Assets/Settings/VolumeProfiles/PCB_CoastRun.asset";

        [MenuItem("Drip Kings/World/Rebuild Coast Run Look")]
        public static void Rebuild()
        {
            VolumeProfile profile = EnsureProfile(force: true);
            Debug.Log("DRIP_KINGS_PCB_LOOK: " + AssetDatabase.GetAssetPath(profile));
        }

        public static VolumeProfile EnsureProfile(bool force = false)
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                System.IO.Directory.CreateDirectory("Assets/Settings/VolumeProfiles");
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }
            else if (!force && profile.components.Count > 0)
            {
                return profile;
            }

            // ACES keeps the bright beach and the shaded shopfronts in the same exposure
            // instead of blowing the sand out to white.
            Tonemapping tonemapping = Effect<Tonemapping>(profile);
            tonemapping.mode.Override(TonemappingMode.ACES);

            ColorAdjustments color = Effect<ColorAdjustments>(profile);
            // ACES costs about a stop of midtones; give some of it back.
            color.postExposure.Override(0.45f);
            color.contrast.Override(14f);
            color.saturation.Override(10f);

            WhiteBalance whiteBalance = Effect<WhiteBalance>(profile);
            whiteBalance.temperature.Override(10f);
            whiteBalance.tint.Override(2f);

            // The sun sits low and off to one side, so a little bloom does most of the
            // "late afternoon" work on chrome, glass and the water highlights.
            Bloom bloom = Effect<Bloom>(profile);
            bloom.threshold.Override(0.82f);
            bloom.intensity.Override(0.6f);
            bloom.scatter.Override(0.62f);
            bloom.tint.Override(new Color(1f, 0.93f, 0.84f));

            Vignette vignette = Effect<Vignette>(profile);
            vignette.intensity.Override(0.24f);
            vignette.smoothness.Override(0.45f);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static T Effect<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (!profile.TryGet(out T component))
            {
                component = profile.Add<T>();
                // VolumeProfile.Add only fills the component list; the component has to be
                // written into the profile asset or it is gone on the next reload.
                AssetDatabase.AddObjectToAsset(component, profile);
            }
            return component;
        }

        private static void Override<T>(this VolumeParameter<T> parameter, T value)
        {
            parameter.overrideState = true;
            parameter.value = value;
        }
    }
}
#endif
