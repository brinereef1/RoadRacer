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
    private Canvas[] shotCanvases;
    private float originalScale;
    private float originalFixedStep;
    private readonly List<Behaviour> hiddenUI = new List<Behaviour>();
    private bool drivingPoseSaved;
    private Pose drivingPose;
    private float drivingFov;

    public void PlayTrafficShot(BoxCollider player, BoxCollider other, ShotType type)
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
        shotPlayer = player;
        shotTraffic = other;
        shotStart = Time.unscaledTime;
        passSeparation = other.transform.TransformPoint(other.center) - player.transform.TransformPoint(player.center);
        shotSide = Mathf.Sign(passSeparation.x);
        passLength = Mathf.Max(0.6f, Mathf.Abs(player.size.z * player.transform.lossyScale.z) * 0.5f);
        if (type != ShotType.Pass) SetShotSpeed(slowMotionSpeed);
    }

    private void SetShotSpeed(float rate)
    {
        Time.timeScale = originalScale * rate;
        Time.fixedDeltaTime = originalFixedStep * rate;
        AudioManager.SetPlaybackRate(rate);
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
        if (t >= 1f || shotPlayer == null || shotTraffic == null || !shotTraffic.gameObject.activeInHierarchy)
        {
            EndTrafficShot();
            return;
        }

        drivingPose = new Pose(transform.position, transform.rotation);
        drivingFov = cam.fieldOfView;
        drivingPoseSaved = true;

        float arc = Mathf.SmoothStep(0f, 1f, t);
        Vector3 focus;
        Vector3 offset;
        if (crash)
        {
            // Orbit the contact seam, with a short recoil at impact.
            Bounds body = shotPlayer.bounds;
            Bounds other = shotTraffic.bounds;
            Vector3 separation = other.center - body.center;
            float length = Mathf.Max(0.6f, body.extents.z);
            focus = body.center;
            focus.z = (body.max.z + other.min.z) * 0.5f;
            focus.x += separation.x * 0.5f;
            float gap = Mathf.Max(0f, other.min.z - body.max.z);
            float radius = length * 2.65f + gap * 0.55f + Mathf.Abs(separation.x) * 0.25f;
            float angle = Mathf.Lerp(-32f, 24f, arc) * Mathf.Deg2Rad;
            float recoil = Mathf.Sin(t * 42f) * Mathf.Exp(-12f * t);
            offset = new Vector3(-shotSide * Mathf.Cos(angle), -0.15f + arc * 0.48f, Mathf.Sin(angle))
                     * (radius + length * 0.12f * recoil);
        }
        else
        {
            // Follow the rendered player exactly. Dampen only the relative movement
            // so the camera never falls behind when the simulation speeds back up.
            Vector3 center = shotPlayer.transform.TransformPoint(shotPlayer.center);
            Vector3 otherCenter = shotTraffic.transform.TransformPoint(shotTraffic.center);
            float follow = 1f - Mathf.Exp(-22f * Time.unscaledDeltaTime);
            passSeparation = Vector3.Lerp(passSeparation, otherCenter - center, follow);
            focus = center;
            focus.x += Mathf.Clamp(passSeparation.x * 0.5f, -passLength, passLength);
            focus.z += Mathf.Clamp(passSeparation.z * 0.35f, -passLength, passLength);
            offset = new Vector3(shotSide * Mathf.Lerp(-0.65f, 0.35f, arc),
                Mathf.Lerp(-0.24f, 0.38f, arc), Mathf.Lerp(-3.1f, -2.55f, arc)) * passLength;
            offset.z -= focus.z - center.z;
        }

        Quaternion rotation = Quaternion.LookRotation(-offset) *
                              Quaternion.Euler(0f, 0f, shotSide * Mathf.Lerp(6f, -2f, arc));
        bool pass = shotType == ShotType.Pass;
        float release = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(pass ? 0.68f : 0.86f, 1f, t));
        float blend = 1f;
        if (pass)
        {
            // A straight dolly from an interior view would travel through the vehicle.
            if (view == CamView.Follow || view == CamView.StaticCenter)
                blend = Mathf.SmoothStep(0f, 1f, t / 0.23f) * (1f - release);
            float entry = Mathf.SmoothStep(0f, 1f, t / 0.08f);
            release = Mathf.Max(1f - entry, release);
        }
        transform.SetPositionAndRotation(Vector3.Lerp(drivingPose.position, focus + offset, blend),
            Quaternion.Slerp(drivingPose.rotation, rotation, blend));
        cam.fieldOfView = Mathf.Lerp(drivingFov, Mathf.Lerp(52f, 44f, arc), blend);
        SetShotSpeed(Mathf.Lerp(slowMotionSpeed, 1f, release));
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
