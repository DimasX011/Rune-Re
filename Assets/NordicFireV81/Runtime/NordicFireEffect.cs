using UnityEngine;

namespace NordicFireV81
{
    [DisallowMultipleComponent]
    public sealed class NordicFireEffect : MonoBehaviour
    {
        public MeshRenderer[] flameSheets;
        public Texture2D[] flameFrames;
        public MeshRenderer[] sparks;
        public Light fireLight;
        public float framesPerSecond = 18f;
        public float sparkHeight = .75f;
        public float sparkSpread = .25f;
        public float flickerAmount = .20f;

        Vector3[] positions, scales;
        MaterialPropertyBlock block;
        float baseIntensity, seed;
        Color baseColor;
        bool lightCaptured;

        void OnEnable()
        {
            block = new MaterialPropertyBlock();
            seed = Mathf.Abs(transform.position.x * .317f + transform.position.z * .731f);
            int count = flameSheets == null ? 0 : flameSheets.Length;
            positions = new Vector3[count];
            scales = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                if (!flameSheets[i]) continue;
                positions[i] = flameSheets[i].transform.localPosition;
                scales[i] = flameSheets[i].transform.localScale;
            }
            if (fireLight)
            {
                baseIntensity = fireLight.intensity;
                baseColor = fireLight.color;
                lightCaptured = true;
            }
        }

        void LateUpdate()
        {
            float time = Time.time;
            float flicker = Mathf.PerlinNoise(seed + 13f, time * 7f) * 2f - 1f;
            Camera cam = Camera.main;
            if (flameSheets != null && flameFrames != null && flameFrames.Length > 0)
            {
                for (int i = 0; i < flameSheets.Length; i++)
                {
                    MeshRenderer sheet = flameSheets[i];
                    if (!sheet) continue;
                    float speed = framesPerSecond * (1f + .04f * i);
                    int frame = Mathf.FloorToInt(Mathf.Repeat(time * speed + 7f * i + seed, flameFrames.Length));
                    sheet.GetPropertyBlock(block);
                    block.SetTexture("_MainTex", flameFrames[frame]);
                    block.SetTexture("_BaseMap", flameFrames[frame]);
                    sheet.SetPropertyBlock(block);
                    float noise = Mathf.PerlinNoise(seed + i * 3.7f, time * 4f) - .5f;
                    sheet.transform.localPosition = positions[i] + Vector3.right * (noise * .035f);
                    Vector3 size = scales[i];
                    size.y *= 1f + noise * .18f + flicker * .06f;
                    size.x *= 1f + noise * .12f;
                    sheet.transform.localScale = size;
                    FaceCamera(sheet.transform, cam, (i - (flameSheets.Length - 1) * .5f) * 34f);
                }
            }
            if (sparks != null)
            {
                for (int i = 0; i < sparks.Length; i++)
                {
                    if (!sparks[i]) continue;
                    float cycle = Mathf.Repeat(time * (.67f + .075f * (i % 4)) + i * .3819f + seed, 1f);
                    float angle = i * 2.39996f + cycle * 2f;
                    Transform s = sparks[i].transform;
                    s.localPosition = new Vector3(Mathf.Cos(angle) * sparkSpread * (.2f + .8f * cycle), .19f + cycle * sparkHeight, Mathf.Sin(angle) * sparkSpread * (.2f + .8f * cycle));
                    float size = .038f * Mathf.Sin(cycle * Mathf.PI) * (1f - .5f * cycle);
                    s.localScale = new Vector3(size, size, 1f);
                    FaceCamera(s, cam, 0f);
                }
            }
            if (fireLight && lightCaptured)
            {
                fireLight.intensity = Mathf.Max(0f, baseIntensity * (1f + flicker * flickerAmount));
                fireLight.color = Color.Lerp(baseColor, new Color(1f, .48f, .16f), .12f + .08f * flicker);
            }
        }

        static void FaceCamera(Transform target, Camera camera, float yaw)
        {
            if (!camera) return;
            Vector3 toward = camera.transform.position - target.position;
            toward.y = 0f;
            if (toward.sqrMagnitude > .0001f)
                target.rotation = Quaternion.LookRotation(toward, Vector3.up) * Quaternion.Euler(0f, yaw, 0f);
        }

        void OnDisable()
        {
            if (flameSheets != null && positions != null)
                for (int i = 0; i < flameSheets.Length && i < positions.Length; i++)
                    if (flameSheets[i])
                    {
                        flameSheets[i].transform.localPosition = positions[i];
                        flameSheets[i].transform.localScale = scales[i];
                        flameSheets[i].SetPropertyBlock(null);
                    }
            if (lightCaptured && fireLight)
            {
                fireLight.intensity = baseIntensity;
                fireLight.color = baseColor;
            }
            lightCaptured = false;
        }
    }
}
