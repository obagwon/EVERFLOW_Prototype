using UnityEngine;
using UnityEngine.Serialization;

namespace EverflowMap
{
    [DisallowMultipleComponent]
    public sealed class EF1123EastSpring : MonoBehaviour
    {
        const float ShotSeconds = 3f;
        const float FallSeconds = .52f;
        const float WheelDrainSeconds = .42f;
        const float RaceSeconds = .72f;
        const float RaceStart = FallSeconds + WheelDrainSeconds;
        const float PondStart = RaceStart + RaceSeconds;

        public EFVine completedBridge;
        public Renderer spring, basin;
        public EFPressurePlate lever;
        public EF1123Motion sluice;
        public Transform wheel;
        public Vector3 wheelAxis = Vector3.right;
        public Renderer tailrace;
        public ParticleSystem wheelSpray;
        public Transform cameraPose, seesaw;
        [FormerlySerializedAs("floatBody")] public Transform floatWaterContact;
        public Transform[] pondLeaves;
        public float fullWaterHeight;
        public float rotationToRock;
        [Min(.1f)] public float fillSeconds = 2.65f;

        [Header("Cliff overflow")]
        public Renderer cliffOverflow, cliffPool;
        public Transform cliffBubble;
        [Min(.1f)] public float cliffTravelSeconds = 1.7f;
        [Min(0f)] public float cliffBubbleRise = 2.6f;
        [Min(0f)] public float cliffPoolFillDepth;

        float elapsed, dryWaterHeight;
        bool released;
        Quaternion dryRotation;
        float dryContactHeight;
        Vector3[] dryLeaves;
        float flowTime, wheelSpeed;
        float cliffTime;
        float cliffPoolFullY;
        Vector3 cliffBubbleOrigin, cliffBubbleSize;

        public bool IsFull => released && elapsed >= fillSeconds;
        internal bool CanUseLever => lever != null && lever.CanPress;
        internal bool WaterReleased => lever != null && sluice.IsOpen;

        internal bool NearLever(Vector3 position) => lever != null &&
            (position - lever.transform.position).sqrMagnitude < 16f;

        internal bool TryUseLever(EF1123World world)
        {
            if (lever == null || !lever.TryPress()) return false;
            world.effects?.ShowCutaway(cameraPose, sluice.seconds + PondStart + Mathf.Max(ShotSeconds, fillSeconds));
            return true;
        }

        void Awake()
        {
            dryWaterHeight = basin.transform.position.y;
            dryRotation = seesaw.localRotation;
            dryContactHeight = floatWaterContact.position.y;
            dryLeaves = new Vector3[pondLeaves.Length];
            for (int i = 0; i < pondLeaves.Length; i++) dryLeaves[i] = pondLeaves[i].position;
            spring.enabled = basin.enabled = false;
            if (tailrace != null) tailrace.enabled = false;
            if (cliffOverflow != null) cliffOverflow.enabled = false;
            if (cliffPool != null)
            {
                cliffPoolFullY = cliffPool.transform.position.y;
                cliffPool.enabled = false;
            }
            if (cliffBubble != null)
            {
                cliffBubbleOrigin = cliffBubble.localPosition;
                cliffBubbleSize = cliffBubble.localScale;
                cliffBubble.gameObject.SetActive(false);
            }
        }

        internal void Tick(EF1123World world, float delta)
        {
            if (!released)
            {
                bool sourceOpen = lever != null ? sluice.AtOpenPose :
                    completedBridge != null && completedBridge.source.IsOpen && completedBridge.walkSurface.sharedMesh != null;
                if (!sourceOpen) return;
                released = true;
                spring.enabled = true;
                if (lever == null) world.effects?.ShowCutaway(cameraPose, ShotSeconds);
                return;
            }
            if (lever != null)
            {
                flowTime = Mathf.Min(flowTime + delta, PondStart);
                if (flowTime >= FallSeconds)
                {
                    wheelSpeed = Mathf.MoveTowards(wheelSpeed, 32f, 24f * delta);
                    wheel.Rotate(wheelAxis, wheelSpeed * delta, Space.Self);
                    if (wheelSpray != null && !wheelSpray.isPlaying) wheelSpray.Play();
                }
                tailrace.enabled = flowTime >= RaceStart;
                if (flowTime < PondStart) return;
            }
            if (IsFull)
            {
                TickCliffOverflow(delta);
                return;
            }

            elapsed = Mathf.Min(fillSeconds, elapsed + delta);
            float progress = Mathf.SmoothStep(0, 1, elapsed / fillSeconds);
            basin.enabled = progress > .012f;
            float rise = (fullWaterHeight - dryWaterHeight) * progress;
            var surface = basin.transform.position;
            surface.y = dryWaterHeight + rise;
            basin.transform.position = surface;
            // The ramp, rod, and float share the hinge transform.
            float tilt = Mathf.InverseLerp(dryContactHeight, fullWaterHeight, surface.y);
            seesaw.localRotation = dryRotation * Quaternion.Euler(rotationToRock * tilt, 0, 0);

            for (int i = 0; i < pondLeaves.Length; i++)
                pondLeaves[i].position = dryLeaves[i] + Vector3.up * rise;
        }

        void TickCliffOverflow(float delta)
        {
            if (cliffOverflow == null) return;

            cliffTime += delta;
            cliffOverflow.enabled = true;
            float poolTime = cliffTime - cliffTravelSeconds;
            if (poolTime < 0f || cliffPool == null) return;

            const float fillDuration = 1.15f;
            float remainingRise = cliffPoolFillDepth * (1f - Mathf.SmoothStep(0f, 1f, poolTime / fillDuration));
            if (!cliffPool.enabled || poolTime < fillDuration + delta)
            {
                var position = cliffPool.transform.position;
                position.y = cliffPoolFullY - remainingRise;
                cliffPool.transform.position = position;
            }
            cliffPool.enabled = true;
            if (cliffBubble == null) return;

            const float riseSeconds = 2.25f;
            const float pauseSeconds = .45f;
            float cycle = Mathf.Repeat(poolTime, riseSeconds + pauseSeconds);
            bool rising = cycle < riseSeconds;
            if (cliffBubble.gameObject.activeSelf != rising)
                cliffBubble.gameObject.SetActive(rising);
            if (!rising) return;

            float progress = cycle / riseSeconds;
            cliffBubble.localPosition = cliffBubbleOrigin + Vector3.up * (cliffBubbleRise * progress - remainingRise);
            float emerge = Mathf.SmoothStep(.35f, 1f, progress / .25f);
            float disappear = Mathf.SmoothStep(1f, .05f, (progress - .85f) / .15f);
            cliffBubble.localScale = cliffBubbleSize * (emerge * disappear);
        }

        internal float ArrivalFor(Renderer renderer, float existing)
        {
            if (renderer == cliffOverflow) return Mathf.Clamp01(cliffTime / cliffTravelSeconds);
            if (lever == null) return existing;
            if (renderer == spring) return Mathf.Clamp01(flowTime / RaceStart);
            if (renderer == tailrace) return Mathf.Clamp01((flowTime - RaceStart) / RaceSeconds);
            return existing;
        }
    }
}
