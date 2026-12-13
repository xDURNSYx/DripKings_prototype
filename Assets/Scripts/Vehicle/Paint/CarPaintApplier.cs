using System.Collections.Generic;
using UnityEngine;

namespace DripKings.Vehicles.Paint
{
    /// <summary>
    /// Put this on a car prefab. It swaps the body material slots to a PaintJob.
    ///
    /// Note the per-renderer slot list. A car exported from a generative tool
    /// often arrives as one mesh with one material, which means "paint the car"
    /// would also paint the glass, tyres and trim. Split the body into its own
    /// submesh in Blender, then point this at that slot only.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CarPaintApplier : MonoBehaviour
    {
        [System.Serializable]
        public struct PaintTarget
        {
            public Renderer renderer;

            [Tooltip("Which material slots on this renderer are body paint. " +
                     "Leave empty to paint every slot on it.")]
            public int[] materialSlots;
        }

        [SerializeField] List<PaintTarget> targets = new List<PaintTarget>();
        [SerializeField] PaintJob startingPaint;

        public PaintJob Current { get; private set; }

        void Start()
        {
            if (startingPaint != null)
                Apply(startingPaint);
        }

        /// <summary>Repaint the car. Safe to call from shop UI, save loading or a spawner.</summary>
        public bool Apply(PaintJob job)
        {
            if (job == null) return false;

            var mat = CarPaintLibrary.Get(job);
            if (mat == null) return false;

            for (int t = 0; t < targets.Count; t++)
            {
                var target = targets[t];
                if (target.renderer == null) continue;

                // sharedMaterials, not materials: .materials clones the whole set
                // every call and leaks a material per car per repaint.
                var mats = target.renderer.sharedMaterials;

                if (target.materialSlots == null || target.materialSlots.Length == 0)
                {
                    for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                }
                else
                {
                    for (int i = 0; i < target.materialSlots.Length; i++)
                    {
                        int slot = target.materialSlots[i];
                        if (slot >= 0 && slot < mats.Length) mats[slot] = mat;
                    }
                }

                target.renderer.sharedMaterials = mats;
            }

            Current = job;
            return true;
        }

        [ContextMenu("Collect Renderers In Children")]
        void CollectRenderers()
        {
            targets.Clear();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                targets.Add(new PaintTarget { renderer = r, materialSlots = new int[0] });
        }
    }
}
