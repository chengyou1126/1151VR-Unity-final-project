#if UNITY_ANDROID && !UNITY_EDITOR
using System.Collections;
using Google.XR.Cardboard;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using UnityEngine.XR.Management;

public sealed class CardboardSession : MonoBehaviour
{
    const float CanvasDistance = 0.85f;
    const float CanvasWidth = 1.05f;
    static readonly Vector2 CanvasSize = new Vector2(2048f, 1152f);

    Camera viewCamera;
    bool scanOpen;
    public static bool Active { get; private set; }
    public static bool TriggerPressed => Active && Api.IsTriggerPressed;

    IEnumerator Start()
    {
        var xr = XRGeneralSettings.Instance?.Manager;
        var loader = xr?.activeLoader as Google.XR.Cardboard.XRLoader;
        if (loader == null)
        {
            Debug.LogError("The Android build did not start the Google Cardboard XR loader.");
            yield break;
        }

        var display = loader.GetLoadedSubsystem<XRDisplaySubsystem>();
        while (display != null && !display.running)
            yield return null;
        if (display == null)
        {
            Debug.LogError("Google Cardboard did not provide an XR display.");
            yield break;
        }

        Active = true;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        Api.HasDeviceParams();
        SceneManager.sceneLoaded += OnSceneLoaded;
        Application.onBeforeRender += BeforeRender;
        ConfigureCamera();
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Application.onBeforeRender -= BeforeRender;
        Active = false;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ConfigureCamera();
    }

    void ConfigureCamera()
    {
        viewCamera = Camera.main;
        if (viewCamera == null) return;

        if (!viewCamera.TryGetComponent<TrackedPoseDriver>(out var pose))
        {
            pose = viewCamera.gameObject.AddComponent<TrackedPoseDriver>();
            pose.trackingType = TrackedPoseDriver.TrackingType.RotationOnly;
            pose.ignoreTrackingState = true;
            pose.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
            pose.rotationInput = new InputActionProperty(new InputAction(
                "Cardboard head rotation", InputActionType.Value, "<XRHMD>/centerEyeRotation",
                expectedControlType: "Quaternion"));
        }

        var canvas = UIManager.Instance.Canvas;
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = viewCamera;
        var rect = (RectTransform)canvas.transform;
        rect.sizeDelta = CanvasSize;
        rect.localScale = Vector3.one * (CanvasWidth / CanvasSize.x);
        PositionCanvas();
    }

    void Update()
    {
        if (!Active) return;
        if (Api.IsCloseButtonPressed)
        {
            Application.Quit();
            return;
        }

        if (!scanOpen && Api.IsGearButtonPressed)
        {
            scanOpen = true;
            Api.ScanDeviceParams();
        }
        if (Api.HasNewDeviceParams()) Api.ReloadDeviceParams();
        Api.UpdateScreenParams();
        if (GameInput.Recenter.WasPressedThisFrame()) Api.Recenter();
    }

    void OnApplicationFocus(bool focused)
    {
        if (focused) scanOpen = false;
    }

    void LateUpdate()
    {
        if (Active && viewCamera == null) ConfigureCamera();
        PositionCanvas();
    }

    [BeforeRenderOrder(1000)]
    void BeforeRender()
    {
        PositionCanvas();
    }

    void PositionCanvas()
    {
        if (viewCamera == null) return;
        var head = viewCamera.transform;
        UIManager.Instance.Canvas.transform.SetPositionAndRotation(
            head.position + head.forward * CanvasDistance, head.rotation);
    }
}
#endif
