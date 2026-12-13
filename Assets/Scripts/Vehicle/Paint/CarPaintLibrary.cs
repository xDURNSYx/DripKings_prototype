using System.Collections.Generic;
using UnityEngine;

namespace DripKings.Vehicles.Paint
{
    /// <summary>
    /// Hands out one shared Material per PaintJob, created on demand and cached.
    ///
    /// Why not MaterialPropertyBlock: a property block pulls the renderer out of
    /// the SRP Batcher. DripKings puts a lot of cars on screen at once - customers
    /// queueing at the shop, club line-ups, race grids - so one cached material
    /// per paint keeps every car wearing that paint inside the same batch.
    /// </summary>
    public static class CarPaintLibrary
    {
        public const string ShaderName = "DripKings/Chameleon Paint";

        static readonly Dictionary<PaintJob, Material> Cache = new Dictionary<PaintJob, Material>();
        static Shader _shader;

        static class ID
        {
            public static readonly int FaceColor           = Shader.PropertyToID("_FaceColor");
            public static readonly int MidColor            = Shader.PropertyToID("_MidColor");
            public static readonly int FlopColor           = Shader.PropertyToID("_FlopColor");
            public static readonly int ShiftPower          = Shader.PropertyToID("_ShiftPower");
            public static readonly int MidPoint            = Shader.PropertyToID("_MidPoint");
            public static readonly int ShiftSharpness      = Shader.PropertyToID("_ShiftSharpness");
            public static readonly int Metallic            = Shader.PropertyToID("_Metallic");
            public static readonly int Smoothness          = Shader.PropertyToID("_Smoothness");
            public static readonly int ClearCoatToggle     = Shader.PropertyToID("_ClearCoatToggle");
            public static readonly int ClearCoatMask       = Shader.PropertyToID("_ClearCoatMask");
            public static readonly int ClearCoatSmoothness = Shader.PropertyToID("_ClearCoatSmoothness");
            public static readonly int FlakesToggle        = Shader.PropertyToID("_FlakesToggle");
            public static readonly int FlakeColor          = Shader.PropertyToID("_FlakeColor");
            public static readonly int FlakeDensity        = Shader.PropertyToID("_FlakeDensity");
            public static readonly int FlakeCoverage       = Shader.PropertyToID("_FlakeCoverage");
            public static readonly int FlakeStrength       = Shader.PropertyToID("_FlakeStrength");
        }

        const string KeywordClearCoat = "_CLEARCOAT";
        const string KeywordFlakes    = "_FLAKES_ON";

        /// <summary>Runs before the first scene loads, with or without domain reload.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Cache.Clear();
            _shader = null;
        }

        public static Material Get(PaintJob job)
        {
            if (job == null) return null;

            if (Cache.TryGetValue(job, out var cached) && cached != null)
                return cached;

            if (_shader == null)
            {
                _shader = Shader.Find(ShaderName);
                if (_shader == null)
                {
                    Debug.LogError($"[CarPaintLibrary] Shader '{ShaderName}' not found. " +
                                   "If this is a build, add it to Project Settings > Graphics > Always Included Shaders.");
                    return null;
                }
            }

            var mat = new Material(_shader) { name = $"Paint_{job.displayName}" };
            Write(mat, job);
            Cache[job] = mat;
            return mat;
        }

        /// <summary>Pushes a PaintJob's values onto an existing material.</summary>
        public static void Write(Material mat, PaintJob job)
        {
            if (mat == null || job == null) return;

            mat.SetColor(ID.FaceColor, job.faceColor);
            mat.SetColor(ID.MidColor,  job.midColor);
            mat.SetColor(ID.FlopColor, job.flopColor);

            mat.SetFloat(ID.ShiftPower,     job.shiftFalloff);
            mat.SetFloat(ID.MidPoint,       job.midPoint);
            mat.SetFloat(ID.ShiftSharpness, job.shiftSharpness);

            mat.SetFloat(ID.Metallic,   job.metallic);
            mat.SetFloat(ID.Smoothness, job.smoothness);

            mat.SetFloat(ID.ClearCoatToggle,     job.clearCoat ? 1f : 0f);
            mat.SetFloat(ID.ClearCoatMask,       job.clearCoatStrength);
            mat.SetFloat(ID.ClearCoatSmoothness, job.clearCoatSmoothness);
            SetKeyword(mat, KeywordClearCoat, job.clearCoat);

            mat.SetFloat(ID.FlakesToggle, job.flake ? 1f : 0f);
            mat.SetColor(ID.FlakeColor,   job.flakeColor);
            mat.SetFloat(ID.FlakeDensity,  job.flakeDensity);
            mat.SetFloat(ID.FlakeCoverage, job.flakeCoverage);
            mat.SetFloat(ID.FlakeStrength, job.flakeStrength);
            SetKeyword(mat, KeywordFlakes, job.flake);
        }

        static void SetKeyword(Material mat, string keyword, bool on)
        {
            if (on) mat.EnableKeyword(keyword);
            else    mat.DisableKeyword(keyword);
        }
    }
}
