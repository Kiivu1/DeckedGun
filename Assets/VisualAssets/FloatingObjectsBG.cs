using System;
using System.Collections.Generic;
using UnityEngine;

public class FloatingObjectsBG : MonoBehaviour
{
    [Header("Targets")]
    [SerializeField] private List<Transform> objects = new List<Transform>();
    [SerializeField] private bool autoCollectChildrenIfEmpty = true;
    [SerializeField] private int seed = 0; // 0 = random every run

    [Header("Float Limits")]
    [SerializeField, Min(0f)] private float maxFloatAmplitude = 0.75f;
    [SerializeField, Min(0f)] private float maxFloatSpeed = 2.5f;
    [SerializeField] private Vector3 floatAxisMask = new Vector3(0f, 1f, 0f);

    [Header("Rotation Limits")]
    [SerializeField, Min(0f)] private float maxRotationSpeedDeg = 45f; // deg/sec
    [SerializeField] private bool random3DRotation = true;
    [SerializeField] private Vector3 rotationAxisMask = new Vector3(0.25f, 1f, 0.25f);

    [Header("Optional Tilt Wobble (instead of continuous spin)")]
    [SerializeField] private bool useWobbleInsteadOfSpin = false;
    [SerializeField, Range(0f, 90f)] private float maxWobbleAngleDeg = 12f;

    private struct Entry
    {
        public Transform target;
        public Vector3 basePosition;
        public Quaternion baseRotation;

        public Vector3 floatDir;
        public float floatAmplitude;
        public float floatSpeed;
        public float floatPhase;

        public Vector3 rotAxis;
        public float rotSpeed;
        public float wobblePhase;
    }

    private readonly List<Entry> entries = new List<Entry>();
    private float elapsed;

    private void Awake()
    {
        if (objects.Count == 0 && autoCollectChildrenIfEmpty)
        {
            for (int i = 0; i < transform.childCount; i++)
            {
                objects.Add(transform.GetChild(i));
            }
        }

        BuildEntries();
    }

    private void OnValidate()
    {
        maxFloatAmplitude = Mathf.Max(0f, maxFloatAmplitude);
        maxFloatSpeed = Mathf.Max(0f, maxFloatSpeed);
        maxRotationSpeedDeg = Mathf.Max(0f, maxRotationSpeedDeg);
        maxWobbleAngleDeg = Mathf.Clamp(maxWobbleAngleDeg, 0f, 90f);

        floatAxisMask.x = Mathf.Max(0f, floatAxisMask.x);
        floatAxisMask.y = Mathf.Max(0f, floatAxisMask.y);
        floatAxisMask.z = Mathf.Max(0f, floatAxisMask.z);
    }

    private void BuildEntries()
    {
        entries.Clear();

        var rng = seed != 0
            ? new System.Random(seed)
            : new System.Random(Guid.NewGuid().GetHashCode());

        float NextFloat(float min, float max) => min + (float)rng.NextDouble() * (max - min);

        Vector3 baseFloatDir = floatAxisMask.sqrMagnitude > 0.0001f
            ? floatAxisMask.normalized
            : Vector3.up;

        foreach (Transform t in objects)
        {
            if (t == null || t == transform) continue;

            Vector3 rotAxis;
            if (random3DRotation)
            {
                Vector3 raw = new Vector3(
                    NextFloat(-1f, 1f) * rotationAxisMask.x,
                    NextFloat(-1f, 1f) * rotationAxisMask.y,
                    NextFloat(-1f, 1f) * rotationAxisMask.z
                );
                rotAxis = raw.sqrMagnitude > 0.0001f ? raw.normalized : Vector3.up;
            }
            else
            {
                rotAxis = rotationAxisMask.sqrMagnitude > 0.0001f
                    ? rotationAxisMask.normalized
                    : Vector3.up;
            }

            // Slight per-object variation in float direction while staying bounded
            Vector3 jitter = new Vector3(
                NextFloat(-0.25f, 0.25f) * floatAxisMask.x,
                NextFloat(-0.25f, 0.25f) * floatAxisMask.y,
                NextFloat(-0.25f, 0.25f) * floatAxisMask.z
            );
            Vector3 floatDir = (baseFloatDir + jitter);
            floatDir = floatDir.sqrMagnitude > 0.0001f ? floatDir.normalized : Vector3.up;

            float rotSign = rng.NextDouble() < 0.5 ? -1f : 1f;

            entries.Add(new Entry
            {
                target = t,
                basePosition = t.localPosition,
                baseRotation = t.localRotation,

                floatDir = floatDir,
                floatAmplitude = NextFloat(maxFloatAmplitude * 0.15f, maxFloatAmplitude),
                floatSpeed = NextFloat(maxFloatSpeed * 0.2f, maxFloatSpeed),
                floatPhase = NextFloat(0f, Mathf.PI * 2f),

                rotAxis = rotAxis,
                rotSpeed = rotSign * NextFloat(maxRotationSpeedDeg * 0.1f, maxRotationSpeedDeg),
                wobblePhase = NextFloat(0f, Mathf.PI * 2f)
            });
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        elapsed += dt;

        for (int i = 0; i < entries.Count; i++)
        {
            Entry e = entries[i];
            if (e.target == null) continue;

            // Bounded sine-wave bobbing (never drifts away from basePosition)
            float wave = Mathf.Sin(elapsed * e.floatSpeed + e.floatPhase);
            e.target.localPosition = e.basePosition + e.floatDir * (wave * e.floatAmplitude);

            // Rotation: either capped continuous spin or capped back-and-forth wobble
            if (useWobbleInsteadOfSpin)
            {
                float wobble = Mathf.Sin(elapsed * (e.floatSpeed * 0.7f) + e.wobblePhase) * maxWobbleAngleDeg;
                e.target.localRotation = e.baseRotation * Quaternion.AngleAxis(wobble, e.rotAxis);
            }
            else
            {
                float stepAngle = Mathf.Clamp(e.rotSpeed * dt, -maxRotationSpeedDeg * dt, maxRotationSpeedDeg * dt);
                e.target.Rotate(e.rotAxis, stepAngle, Space.Self);
            }
        }
    }
}