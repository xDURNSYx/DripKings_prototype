using System.Collections.Generic;
using UnityEngine;

namespace DripKings.MVP.PanamaCity
{
    /// <summary>A named point on the coast run; also used as a checkpoint/gate label.</summary>
    public readonly struct PcbLandmark
    {
        public readonly float Distance;
        public readonly string Name;

        public PcbLandmark(float distance, string name)
        {
            Distance = distance;
            Name = name;
        }
    }

    /// <summary>One sampled point of the road centreline.</summary>
    public readonly struct PcbRouteSample
    {
        public readonly Vector3 Position;
        public readonly Vector3 Forward;
        public readonly Vector3 Inland;
        public readonly float Distance;

        public PcbRouteSample(Vector3 position, Vector3 forward, Vector3 inland, float distance)
        {
            Position = position;
            Forward = forward;
            Inland = inland;
            Distance = distance;
        }

        /// <summary>Lateral is positive inland (away from the Gulf); height is metres above the road surface.</summary>
        public Vector3 Offset(float lateral, float height)
            => Position + Inland * lateral + Vector3.up * height;

        public Quaternion Rotation => Quaternion.LookRotation(Forward, Vector3.up);
    }

    /// <summary>
    /// Arc-length parameterised centreline of the Panama City Beach coast run.
    /// West end (Camp Helen / Front Beach Road) runs east along the Gulf, then the
    /// route turns north onto US-98 and climbs onto the Hathaway Bridge over
    /// St. Andrew Bay, finishing on the span. Real ground is roughly 21 km; this
    /// course keeps the landmark order and shape at a race-able 6.2 km.
    /// Pure data and math: Edit Mode tests validate it without loading a scene.
    /// </summary>
    public sealed class PcbRoute
    {
        public const float SampleStep = 2f;

        // Cross-section of Front Beach Road, in metres from the centreline.
        public const float RoadHalfWidth = 7f;
        public const float KerbOuter = 7.6f;
        public const float SidewalkOuter = 12.5f;
        public const float BarrierLateral = 7.35f;

        /// <summary>Where the barrier island ends and the bay crossing begins.</summary>
        public const float LandEndStation = 4180f;

        /// <summary>The car starts here, on the west end.</summary>
        public const float StartStation = 40f;

        /// <summary>Finish gate, on the Hathaway Bridge span.</summary>
        public const float FinishStation = 6000f;

        // x = east, y = elevation, z = north. The Gulf of Mexico is to the south (-z).
        private static readonly Vector3[] ControlPoints =
        {
            new Vector3(0f, 0f, 0f),
            new Vector3(320f, 0f, -10f),
            new Vector3(700f, 0f, -22f),
            new Vector3(1080f, 0f, -14f),
            new Vector3(1460f, 0f, 4f),
            new Vector3(1840f, 0f, 16f),
            new Vector3(2220f, 0f, 8f),
            new Vector3(2600f, 0f, -8f),
            new Vector3(2980f, 0f, -16f),
            new Vector3(3360f, 0f, -6f),
            new Vector3(3720f, 0f, 12f),
            new Vector3(4020f, 0f, 34f),
            new Vector3(4240f, 0.8f, 82f),
            new Vector3(4400f, 2.6f, 156f),
            new Vector3(4520f, 5.4f, 262f),
            new Vector3(4620f, 9.4f, 386f),
            new Vector3(4700f, 13.4f, 522f),
            new Vector3(4780f, 16.6f, 670f),
            new Vector3(4860f, 18.6f, 820f),
            new Vector3(4940f, 19.6f, 970f),
            new Vector3(5020f, 19.8f, 1120f),
            new Vector3(5100f, 19.8f, 1270f),
            new Vector3(5180f, 19.8f, 1420f),
            new Vector3(5260f, 19.6f, 1570f),
            new Vector3(5340f, 19.4f, 1720f),
            new Vector3(5420f, 19.2f, 1870f)
        };

        /// <summary>Entry 0 is the start banner; every later entry is a checkpoint gate, last one is the finish.</summary>
        public static readonly PcbLandmark[] Landmarks =
        {
            new PcbLandmark(60f, "WEST END · CAMP HELEN"),
            new PcbLandmark(480f, "CARILLON BEACH"),
            new PcbLandmark(980f, "PINEAPPLE VILLAS"),
            new PcbLandmark(1480f, "TIDEWATER CONDOS"),
            new PcbLandmark(1980f, "PIER PARK"),
            new PcbLandmark(2480f, "CITY PIER"),
            new PcbLandmark(2980f, "SURFSIDE BOARDWALK"),
            new PcbLandmark(3450f, "THOMAS DRIVE"),
            new PcbLandmark(3850f, "EAST END · ST. ANDREWS"),
            new PcbLandmark(4220f, "HATHAWAY BRIDGE APPROACH"),
            new PcbLandmark(4800f, "BAY CROSSING"),
            new PcbLandmark(5400f, "HATHAWAY SPAN"),
            new PcbLandmark(FinishStation, "FINISH · EAST END BRIDGE")
        };

        private readonly List<Vector3> centers = new List<Vector3>(4096);

        public PcbRoute()
        {
            BuildCenters();
        }

        public int CenterCount => centers.Count;

        public float Length => (centers.Count - 1) * SampleStep;

        /// <summary>Gate count excludes the start banner.</summary>
        public static int GateCount => Landmarks.Length - 1;

        /// <summary>Gate 0 is landmark 1: the first entry in Landmarks is the start banner.</summary>
        public static PcbLandmark Gate(int index)
            => Landmarks[Mathf.Clamp(index + 1, 1, Landmarks.Length - 1)];

        public Vector3 CenterAt(int index)
            => centers[Mathf.Clamp(index, 0, centers.Count - 1)];

        public PcbRouteSample SampleAt(float distance)
        {
            float clamped = Mathf.Clamp(distance, 0f, Length);
            int index = Mathf.Clamp(Mathf.FloorToInt(clamped / SampleStep), 0, centers.Count - 2);
            float t = Mathf.Clamp01((clamped - index * SampleStep) / SampleStep);
            Vector3 position = Vector3.Lerp(centers[index], centers[index + 1], t);

            // Central difference keeps the tangent smooth around the east-end curve.
            int previous = Mathf.Max(0, index - 1);
            int next = Mathf.Min(centers.Count - 1, index + 2);
            Vector3 forward = centers[next] - centers[previous];
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-8f) forward = Vector3.forward;
            forward.Normalize();
            Vector3 inland = Vector3.Cross(forward, Vector3.up).normalized;
            return new PcbRouteSample(position, forward, inland, clamped);
        }

        public Vector3 PointAt(float distance, float lateral, float height)
            => SampleAt(distance).Offset(lateral, height);

        public Quaternion RotationAt(float distance)
            => SampleAt(distance).Rotation;

        /// <summary>Approximate station of a world position, used for HUD progress and tests.</summary>
        public float ClosestStation(Vector3 worldPosition)
        {
            int stride = Mathf.Max(1, Mathf.RoundToInt(20f / SampleStep));
            int best = 0;
            float bestSqr = float.MaxValue;
            for (int i = 0; i < centers.Count; i += stride)
            {
                float sqr = (centers[i] - worldPosition).sqrMagnitude;
                if (sqr >= bestSqr) continue;
                bestSqr = sqr;
                best = i;
            }

            int from = Mathf.Max(0, best - stride);
            int to = Mathf.Min(centers.Count - 1, best + stride);
            float bestStation = best * SampleStep;
            for (int i = from; i <= to; i++)
            {
                float sqr = (centers[i] - worldPosition).sqrMagnitude;
                if (sqr >= bestSqr) continue;
                bestSqr = sqr;
                bestStation = i * SampleStep;
            }
            return bestStation;
        }

        private void BuildCenters()
        {
            // 1. Dense Catmull-Rom pass through the control points.
            var dense = new List<Vector3>(8192);
            for (int i = 0; i < ControlPoints.Length - 1; i++)
            {
                Vector3 p0 = ControlPoints[Mathf.Max(0, i - 1)];
                Vector3 p1 = ControlPoints[i];
                Vector3 p2 = ControlPoints[i + 1];
                Vector3 p3 = ControlPoints[Mathf.Min(ControlPoints.Length - 1, i + 2)];
                int steps = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(p1, p2)), 4, 200);
                for (int s = 0; s < steps; s++)
                    dense.Add(CatmullRom(p0, p1, p2, p3, s / (float)steps));
            }
            dense.Add(ControlPoints[ControlPoints.Length - 1]);

            // 2. Resample to a uniform arc length so distance -> position is O(1).
            centers.Add(dense[0]);
            float target = SampleStep;
            float travelled = 0f;
            for (int i = 1; i < dense.Count; i++)
            {
                Vector3 a = dense[i - 1];
                Vector3 b = dense[i];
                float segment = Vector3.Distance(a, b);
                if (segment <= 1e-5f) continue;
                while (travelled + segment >= target)
                {
                    float t = (target - travelled) / segment;
                    centers.Add(Vector3.Lerp(a, b, t));
                    target += SampleStep;
                }
                travelled += segment;
            }

            Vector3 last = dense[dense.Count - 1];
            if (centers.Count < 2) centers.Add(last);
            else if (Vector3.Distance(centers[centers.Count - 1], last) > SampleStep * 0.5f)
                centers.Add(centers[centers.Count - 1] + (last - centers[centers.Count - 1]).normalized * SampleStep);
        }

        private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * (2f * p1
                + (-p0 + p2) * t
                + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2
                + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }
    }
}
