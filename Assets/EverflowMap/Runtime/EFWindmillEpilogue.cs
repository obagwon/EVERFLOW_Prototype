using UnityEngine;

namespace EverflowMap
{
    [DefaultExecutionOrder(-100)]
    public sealed class EFWindmillEpilogue : MonoBehaviour
    {
        public EF1123World world;
        public EFRestoreState restoration;
        public Transform sails, overlook;
        [SerializeField] Transform overlookEnd;
        public Transform[] blossoms;
        public ParticleSystem meadowWind;
        const float Duration = 5f;
        Vector3[] blossomSizes;
        float elapsed, rotationSpeed;
        public bool Playing { get; private set; }
        bool showingOverlook;

        internal void Play()
        {
            if (Playing || world.Finished) return;
            restoration?.Restore();
            blossomSizes = new Vector3[blossoms.Length];
            for (int i = 0; i < blossoms.Length; i++)
            {
                blossomSizes[i] = blossoms[i].localScale;
                blossoms[i].localScale = Vector3.zero;
                blossoms[i].gameObject.SetActive(true);
            }
            meadowWind.Play();
            Playing = true;
            world.effects.ShowCutaway(overlook, world.playUI != null ? float.PositiveInfinity : Duration,
                BeginOverlook, BeginOverlook);
        }

        void BeginOverlook() => showingOverlook = true;

        void Update()
        {
            if (world.Paused || (!Playing && !world.Finished)) return;
            rotationSpeed = Mathf.MoveTowards(rotationSpeed, 30f, 13f * Time.deltaTime);
            sails.Rotate(Vector3.forward, rotationSpeed * Time.deltaTime, Space.Self);
            if (!Playing || !showingOverlook) return;

            elapsed += Time.deltaTime;
            if (overlookEnd != null)
            {
                float travel = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / Duration));
                world.effects.MoveCutaway(
                    Vector3.Lerp(overlook.position, overlookEnd.position, travel),
                    Quaternion.Slerp(overlook.rotation, overlookEnd.rotation, travel));
            }
            for (int i = 0; i < blossoms.Length; ++i)
            {
                float t = Mathf.Clamp01((elapsed - .5f - .75f * i / blossoms.Length) / 1.4f);
                blossoms[i].localScale = blossomSizes[i] * Mathf.SmoothStep(0,1,t);
            }
            if (elapsed < Duration) return;
            Playing = false;
            world.EndWindmillGarden();
        }
    }
}
