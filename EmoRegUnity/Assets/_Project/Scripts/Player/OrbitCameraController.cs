using UnityEngine;
using UnityEngine.InputSystem;

namespace EmoReg
{
    /// <summary>
    /// Spring-arm anti-clipping third-person orbit camera.
    /// Right-mouse-drag controls both Yaw and Pitch (clamped minPitch..maxPitch),
    /// mouse wheel zooms smoothly (minDistance..maxDistance), SphereCast prevents wall/cliff clipping,
    /// clamps safely above terrain and water surfaces, and supports smooth dynamic FOV boosts.
    /// Keeps cursor unlocked and visible at all times.
    /// </summary>
    public sealed class OrbitCameraController : MonoBehaviour
    {
        [Header("Orbit Framing")]
        public float distance = 5.2f;
        public float height = 2.5f;
        public float pitch = 14f;
        public float sensitivity = 0.18f;

        [Header("Pitch, Zoom & Anti-Clipping")]
        public float minPitch = -10f;
        public float maxPitch = 58f;
        public float minDistance = 3.2f;
        public float maxDistance = 8.5f;
        public LayerMask collisionMask = ~0;

        [Header("Spring Arm & Surface Clearance")]
        public float zoomSensitivity = 0.45f;
        public float collisionSphereRadius = 0.28f;
        public float terrainClearance = 0.45f;
        public float waterLevel = 12.6f;
        public float waterClearance = 0.35f;

        [Header("Velocity-Adaptive Framing")]
        public float lateralLagSeconds = 0.085f;
        public float lateralLagMaxOffset = 0.65f;
        public float lateralLagSmoothSpeed = 4.5f;

        public bool InputBlocked { get; set; }
        public float Yaw { get; private set; }

        private Transform target;
        private bool overrideActive;
        private Vector3 overridePos;
        private Quaternion overrideRot;
        private float overrideFov = 54f;
        private float defaultFov = 60f;
        private float targetDynamicFovBoost;
        private float currentDynamicFovBoost;
        private float targetDynamicDistanceOffset;
        private float currentDynamicDistanceOffset;
        private float targetDistance;
        private float smoothedArmDistance;
        private Vector3 prevTargetPos;
        private bool hasPrevTargetPos;
        private float currentLateralLag;
        private Camera cam;

        private readonly RaycastHit[] sphereHitBuffer = new RaycastHit[16];

        private void Awake()
        {
            cam = GetComponent<Camera>();
            if (cam != null) defaultFov = cam.fieldOfView;
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
            targetDistance = Mathf.Clamp(distance, minDistance, maxDistance);
            smoothedArmDistance = targetDistance;
        }

        public void SetTarget(Transform followTarget, float initialYaw = 0f)
        {
            target = followTarget;
            Yaw = initialYaw;
            overrideActive = false;
            targetDistance = Mathf.Clamp(distance, minDistance, maxDistance);
            smoothedArmDistance = targetDistance;
            SnapToTarget();
        }

        public void SetCameraOverride(Vector3 worldPos, Quaternion worldRot, float fov = 52f)
        {
            overrideActive = true;
            overridePos = worldPos;
            overrideRot = worldRot;
            overrideFov = fov;
        }

        public void ClearCameraOverride()
        {
            overrideActive = false;
            hasPrevTargetPos = false;
            currentLateralLag = 0f;
            if (cam != null) cam.fieldOfView = defaultFov + currentDynamicFovBoost;
        }

        public void SetDynamicFovBoost(float extraFov)
        {
            targetDynamicFovBoost = Mathf.Clamp(extraFov, -6f, 14f);
        }

        public void SetDynamicDistanceOffset(float extraDistance)
        {
            targetDynamicDistanceOffset = Mathf.Clamp(extraDistance, -1.0f, 3.0f);
        }

        public void SnapToTarget()
        {
            if (target == null) return;
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
            targetDistance = Mathf.Clamp(distance, minDistance, maxDistance);
            distance = targetDistance;
            currentDynamicDistanceOffset = targetDynamicDistanceOffset;
            float effectiveDist = Mathf.Clamp(distance + currentDynamicDistanceOffset, Mathf.Max(1.8f, minDistance - 1.0f), maxDistance + 3.0f);
            smoothedArmDistance = effectiveDist;
            currentLateralLag = 0f;
            prevTargetPos = target.position;
            hasPrevTargetPos = true;

            Vector3 focus = GetFocusPoint();
            Vector3 desired = ComputeDesiredPosition(focus, effectiveDist);
            desired = ResolveCollisionsAndSurfaceClamps(focus, desired, out float resolvedDist);
            smoothedArmDistance = resolvedDist;

            transform.position = desired;
            transform.LookAt(focus);
        }

        private void LateUpdate()
        {
            if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
            if (!Cursor.visible) Cursor.visible = true;

            float dt = Mathf.Min(Time.deltaTime, 0.05f);

            if (overrideActive)
            {
                float k = 1f - Mathf.Exp(-5f * dt);
                transform.position = Vector3.Lerp(transform.position, overridePos, k);
                transform.rotation = Quaternion.Slerp(transform.rotation, overrideRot, k);
                if (cam != null) cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, overrideFov, k);
                return;
            }

            if (target == null) return;

            Mouse mouse = Mouse.current;
            if (!InputBlocked && mouse != null)
            {
                if (mouse.rightButton.isPressed)
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    Yaw += delta.x * sensitivity;
                    pitch = Mathf.Clamp(pitch - delta.y * sensitivity, minPitch, maxPitch);
                }

                float scrollY = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scrollY) > 0.01f)
                {
                    float scrollNotches = Mathf.Abs(scrollY) > 10f ? (scrollY / 120f) : scrollY;
                    scrollNotches = Mathf.Clamp(scrollNotches, -2.5f, 2.5f);
                    targetDistance = Mathf.Clamp(targetDistance - scrollNotches * zoomSensitivity * 2.0f, minDistance, maxDistance);
                }
            }

            distance = Mathf.Lerp(distance, targetDistance, 1f - Mathf.Exp(-10f * dt));
            currentDynamicDistanceOffset = Mathf.Lerp(
                currentDynamicDistanceOffset,
                targetDynamicDistanceOffset,
                1f - Mathf.Exp(-4.8f * dt));
            float effectiveDistance = Mathf.Clamp(
                distance + currentDynamicDistanceOffset,
                Mathf.Max(1.8f, minDistance - 1.0f),
                maxDistance + 3.0f);

            // Gentle lateral chase lag when carving turns or gliding (reset cleanly on teleports)
            Vector3 camRight = Quaternion.Euler(0f, Yaw, 0f) * Vector3.right;
            float desiredLateralLag = 0f;
            if (hasPrevTargetPos && dt > 0.0001f)
            {
                Vector3 targetDelta = target.position - prevTargetPos;
                if (targetDelta.sqrMagnitude <= 25f)
                {
                    Vector3 horizVel = new Vector3(targetDelta.x / dt, 0f, targetDelta.z / dt);
                    float lateralSpeed = Vector3.Dot(horizVel, camRight);
                    desiredLateralLag = Mathf.Clamp(-lateralSpeed * lateralLagSeconds, -lateralLagMaxOffset, lateralLagMaxOffset);
                }
                else
                {
                    currentLateralLag = 0f;
                }
            }
            prevTargetPos = target.position;
            hasPrevTargetPos = true;
            currentLateralLag = Mathf.Lerp(currentLateralLag, desiredLateralLag, 1f - Mathf.Exp(-lateralLagSmoothSpeed * dt));

            Vector3 focus = GetFocusPoint();
            Vector3 framedFocus = focus + camRight * (currentLateralLag * 0.35f);
            Vector3 idealPos = ComputeDesiredPosition(focus, effectiveDistance) + camRight * currentLateralLag;
            Vector3 clampedIdeal = ResolveCollisionsAndSurfaceClamps(focus, idealPos, out float hitDist);

            // Fast retract when blocked, gentle extend back when unobstructed
            float armSpeed = hitDist < smoothedArmDistance ? 18f : 7f;
            smoothedArmDistance = Mathf.Lerp(smoothedArmDistance, hitDist, 1f - Mathf.Exp(-armSpeed * dt));

            Vector3 armDir = idealPos - focus;
            float idealLen = armDir.magnitude;
            Vector3 finalDesired = idealLen > 0.001f
                ? focus + (armDir / idealLen) * smoothedArmDistance
                : clampedIdeal;
            finalDesired = ClampAboveTerrainAndWater(finalDesired);

            transform.position = Vector3.Lerp(transform.position, finalDesired, 1f - Mathf.Exp(-12f * dt));
            transform.LookAt(framedFocus);

            if (cam != null)
            {
                currentDynamicFovBoost = Mathf.Lerp(currentDynamicFovBoost, targetDynamicFovBoost, 1f - Mathf.Exp(-6f * dt));
                float targetFov = defaultFov + currentDynamicFovBoost;
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, 1f - Mathf.Exp(-8f * dt));
            }
        }

        private Vector3 GetFocusPoint()
        {
            return target.position + Vector3.up * 1.35f;
        }

        private Vector3 ComputeDesiredPosition(Vector3 focus, float armDist)
        {
            Vector3 offset = Quaternion.Euler(pitch, Yaw, 0f) * new Vector3(0f, 0f, -armDist) + Vector3.up * (height * 0.35f);
            return focus + offset;
        }

        private Vector3 ResolveCollisionsAndSurfaceClamps(Vector3 focus, Vector3 desired, out float resolvedDistance)
        {
            Vector3 toCamera = desired - focus;
            float maxLen = toCamera.magnitude;
            resolvedDistance = maxLen;

            if (maxLen > 0.05f)
            {
                Vector3 dir = toCamera / maxLen;
                int effectiveMask = BuildEffectiveCollisionMask();
                int hitCount = Physics.SphereCastNonAlloc(
                    focus,
                    collisionSphereRadius,
                    dir,
                    sphereHitBuffer,
                    maxLen,
                    effectiveMask,
                    QueryTriggerInteraction.Ignore);

                float closest = maxLen;
                for (int i = 0; i < hitCount; i++)
                {
                    RaycastHit hit = sphereHitBuffer[i];
                    if (hit.collider == null || hit.collider.isTrigger) continue;
                    Transform ht = hit.collider.transform;
                    if (ht == target || ht.IsChildOf(target)) continue;
                    if (hit.distance < 0.05f) continue;

                    float candidate = Mathf.Max(0.65f, hit.distance - 0.06f);
                    if (candidate < closest)
                    {
                        closest = candidate;
                    }
                }

                resolvedDistance = closest;
                desired = focus + dir * closest;
            }

            return ClampAboveTerrainAndWater(desired);
        }

        private Vector3 ClampAboveTerrainAndWater(Vector3 worldPos)
        {
            Terrain activeTerrain = Terrain.activeTerrain;
            if (activeTerrain != null)
            {
                float terrainY = activeTerrain.SampleHeight(worldPos) + activeTerrain.transform.position.y;
                float minAllowedY = terrainY + terrainClearance;

                // Keep camera safely above open-world lake surface when over underwater terrain
                if (terrainY < waterLevel && worldPos.x > 25f && worldPos.x < 158f && worldPos.z > 130f && worldPos.z < 270f)
                {
                    minAllowedY = Mathf.Max(minAllowedY, waterLevel + waterClearance);
                }

                if (worldPos.y < minAllowedY)
                {
                    worldPos.y = minAllowedY;
                }
            }

            return worldPos;
        }

        private int BuildEffectiveCollisionMask()
        {
            int mask = collisionMask.value;

            // Built-in non-blocking layers
            mask &= ~(1 << 2); // Ignore Raycast
            mask &= ~(1 << 4); // Water
            mask &= ~(1 << 5); // UI

            // Project-convention optional layers (checked safely without assuming TagManager indices)
            ExcludeLayerIfExists(ref mask, "Player");
            ExcludeLayerIfExists(ref mask, "FoliageNoCollide");
            ExcludeLayerIfExists(ref mask, "CameraIgnore");
            ExcludeLayerIfExists(ref mask, "WaterTrigger");

            return mask;
        }

        private static void ExcludeLayerIfExists(ref int mask, string layerName)
        {
            int idx = LayerMask.NameToLayer(layerName);
            if (idx >= 0 && idx < 32)
            {
                mask &= ~(1 << idx);
            }
        }
    }
}
