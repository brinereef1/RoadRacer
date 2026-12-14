using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.UI;

public partial class CameraFollow
{
    public enum ShotType { Pass, Bump, Crash }

    [TabGroup("Camera", "Traffic Shots")]
    [Min(0.1f)] [SerializeField] private float passDuration = 0.85f;
    [TabGroup("Camera", "Traffic Shots")]
    [Min(0.1f)] [SerializeField] private float crashDuration = 1.65f;
    [TabGroup("Camera", "Traffic Shots")]
    [Range(0.05f, 1f)] [SerializeField] private float slowMotionSpeed = 0.14f;

    public bool ShotActive { get; private set; }

    private ShotType shotType;
    private BoxCollider shotPlayer;
    private BoxCollider shotTraffic;
    private float shotStart;
    private float shotSide;
    private float passLength;
    private Vector3 passSeparation;
    private bool oncomingShot;
    private bool nitroShot;
    private float trafficWeight;
    private Canvas[] shotCanvases;
    private float originalScale;
    private float originalFixedStep;
    private readonly List<Behaviour> hiddenUI = new List<Behaviour>();
    private bool drivingPoseSaved;
    private Pose drivingPose;
    private float drivingFov;

    public void PlayTrafficShot(BoxCollider player, BoxCollider other, ShotType type, bool oncoming = false)
    {
        if (!isActiveAndEnabled || cam == null || player == null || other == null || Time.timeScale <= 0f)
            return;
        if (ShotActive && type <= shotType) return;

        if (!ShotActive)
        {
            originalScale = Time.timeScale;
            originalFixedStep = Time.fixedDeltaTime;
            foreach (Canvas canvas in shotCanvases)
            {
                if (canvas == null || !canvas.enabled) continue;
                if (canvas.TryGetComponent(out GraphicRaycaster raycaster) && raycaster.enabled)
                {
                    hiddenUI.Add(raycaster);
                    raycaster.enabled = false;
                }
                hiddenUI.Add(canvas);
                canvas.enabled = false;
            }
            ShotActive = true;
        }

        shotType = type;
        oncomingShot = oncoming;
        nitroShot = car != null && car.IsBoosting;
        trafficWeight = 1f;
        shotPlayer = player;
        shotTraffic = other;
        shotStart = Time.unscaledTime;
        passSeparation = other.transform.TransformPoint(other.center) - player.transform.TransformPoint(player.center);
        shotSide = Mathf.Sign(passSeparation.x);
        passLength = Mathf.Max(0.6f, Mathf.Abs(player.size.z * player.transform.lossyScale.z) * 0.5f);
        SetShotSpeed(ShotRate(0f));
    }

    private void SetShotSpeed(float rate)
    {
        if (Mathf.Approximately(Time.timeScale, originalScale * rate)) return;
        Time.timeScale = originalScale * rate;
        Time.fixedDeltaTime = originalFixedStep * rate;
        AudioManager.SetPlaybackRate(rate);
    }

    private static float Ease(float start, float end, float t)
    {
        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, t));
    }

    private float ShotRate(float t)
    {
        // Stretch the instant of contact, then let the action catch up as the camera pulls back.
        float rate = slowMotionSpeed;
        if (shotType == ShotType.Crash)
            rate *= Mathf.Lerp(0.38f, 1f, Ease(0.32f, 0.75f, t));
        else if (shotType == ShotType.Pass)
            rate *= Mathf.Lerp(oncomingShot ? 0.25f : 0.55f, 1f, Ease(0.18f, 0.58f, t));

        float release = Ease(shotType == ShotType.Pass ? 0.72f : 0.86f, 1f, t);
        return Mathf.Lerp(rate, 1f, release);
    }

    // Keep normal follow smoothing, gear kicks and FOV independent of the shot.
    private void RestoreDrivingPose()
    {
        if (!drivingPoseSaved) return;
        transform.SetPositionAndRotation(drivingPose.position, drivingPose.rotation);
        if (cam != null) cam.fieldOfView = drivingFov;
        drivingPoseSaved = false;
    }

    private void UpdateTrafficShot()
    {
        bool crash = shotType == ShotType.Crash;
        float t = (Time.unscaledTime - shotStart) / (crash ? crashDuration : passDuration);
        if (t >= 1f || shotPlayer == null)
        {
            EndTrafficShot();
            return;
        }

        drivingPose = new Pose(transform.position, transform.rotation);
        drivingFov = cam.fieldOfView;
        drivingPoseSaved = true;

        Vector3 center = shotPlayer.transform.TransformPoint(shotPlayer.center);
        TrackTraffic(center);
        if (crash) FrameImpact(center, t);
        else FramePass(center, t);
        SetShotSpeed(ShotRate(t));
    }

    private void TrackTraffic(Vector3 center)
    {
        // A pooled vehicle may reappear far ahead before the camera finishes its move.
        if (shotTraffic != null && shotTraffic.gameObject.activeInHierarchy)
        {
            Vector3 separation = shotTraffic.transform.TransformPoint(shotTraffic.center) - center;
            if (Mathf.Abs(separation.z - passSeparation.z) < 25f)
            {
                float follow = 1f - Mathf.Exp(-24f * Time.unscaledDeltaTime);
                passSeparation = Vector3.Lerp(passSeparation, separation, follow);
                return;
            }
        }

        shotTraffic = null;
        trafficWeight = Mathf.MoveTowards(trafficWeight, 0f, Time.unscaledDeltaTime * 6f);
    }

    private void FramePass(Vector3 center, float t)
    {
        bool bump = shotType == ShotType.Bump;
        float sweep = Ease(0.1f, 0.82f, t);
        float dive = Mathf.Sin(Mathf.PI * sweep);
        float separation = Mathf.Abs(passSeparation.z) / passLength;
        float track = trafficWeight * (1f - Ease(1.5f, 5f, separation)) * (1f - sweep);
        Vector3 focus = center;
        focus.x += Mathf.Clamp(passSeparation.x * 0.48f, -passLength, passLength) * track;
        focus.z += Mathf.Clamp(passSeparation.z * 0.32f, -passLength, passLength) * track;

        // Start behind the gap, drop to wheel height, then arc around the clear rear quarter.
        float angle = Mathf.Lerp(0f, oncomingShot ? 43f : 34f, sweep) * Mathf.Deg2Rad;
        float radius = passLength * (3.35f - 0.85f * dive + 0.28f * sweep);
        float height = passLength * (0.22f - 0.54f * dive + 0.4f * sweep);
        Vector3 position = center + new Vector3(-shotSide * Mathf.Sin(angle) * radius,
            height, -Mathf.Cos(angle) * radius);
        float roll = shotSide * (Mathf.Lerp(5f, -4f, sweep) + 4f * dive);
        float fov = 54f + (nitroShot ? 13f : 7f) * dive - 6f * sweep;
        if (bump)
        {
            float kick = Mathf.Sin(40f * t) * Mathf.Exp(-14f * t);
            position.y += passLength * 0.12f * kick;
            roll += 5f * kick;
        }

        // Keep the lens outside the vehicle when switching from hood or cockpit.
        float blend = 1f;
        if (view == CamView.Follow || view == CamView.StaticCenter)
            blend = Ease(0f, 0.19f, t) * (1f - Ease(0.7f, 1f, t));
        SetShotPose(position, focus, roll, fov, blend);
    }

    private void FrameImpact(Vector3 center, float t)
    {
        // The first beat stays tight on the contact point. Rise above both vehicles as they separate.
        float rise = Ease(0.24f, 0.96f, t);
        float arc = 0.35f * t + 0.65f * Ease(0f, 1f, t);
        float recoil = Mathf.Sin(52f * t) * Mathf.Exp(-15f * t) * (nitroShot ? 1.5f : 1f);
        Vector3 focus = center + passSeparation * (0.5f * trafficWeight);
        float angle = Mathf.Lerp(-38f, oncomingShot ? 48f : 28f, arc) * Mathf.Deg2Rad;
        float spread = Mathf.Max(0f, passSeparation.magnitude - 2f * passLength);
        float radius = passLength * (2.45f + 1.05f * rise + 0.18f * recoil) + spread * 0.55f;
        float height = passLength * Mathf.Lerp(-0.28f, oncomingShot ? 2.7f : 1.85f, rise);
        Vector3 position = focus + new Vector3(-shotSide * Mathf.Cos(angle) * radius,
            height, Mathf.Sin(angle) * radius);
        float roll = shotSide * (Mathf.Lerp(9f, -3f, arc) + 4f * recoil);
        float fov = Mathf.Lerp(59f, 48f, rise) + 5f * recoil;
        SetShotPose(position, focus, roll, fov, 1f);
    }

    private void SetShotPose(Vector3 position, Vector3 focus, float roll, float fov, float blend)
    {
        Quaternion rotation = Quaternion.LookRotation(focus - position) * Quaternion.Euler(0f, 0f, roll);
        transform.SetPositionAndRotation(Vector3.Lerp(drivingPose.position, position, blend),
            Quaternion.Slerp(drivingPose.rotation, rotation, blend));
        cam.fieldOfView = Mathf.Lerp(drivingFov, fov, blend);
    }

    public void EndTrafficShot()
    {
        if (!ShotActive) return;
        ShotActive = false;
        RestoreDrivingPose();
        SyncCockpit();
        Time.timeScale = originalScale;
        Time.fixedDeltaTime = originalFixedStep;
        AudioManager.EndSlowMotion();
        foreach (Behaviour item in hiddenUI)
            if (item != null) item.enabled = true;
        hiddenUI.Clear();
        shotPlayer = null;
        shotTraffic = null;
    }
}
