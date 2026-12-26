using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using DebtSight;

public class DebtSightARPlacement : MonoBehaviour
{
    [Header("AR References")]
    public ARRaycastManager raycastManager;
    public GameObject visualizerPrefab;
    public DebtSightBridge bridge;

    [Header("Placement Settings")]
    public float surfaceOffset = 0.01f;
    public bool allowReposition = true;

    private GameObject placedVisualizer;

    private static readonly List<ARRaycastHit> Hits =
        new List<ARRaycastHit>();

    private void Update()
    {
        if (!TryGetPointerDown(out Vector2 screenPosition,
                               out int pointerId,
                               out bool isTouch))
        {
            return;
        }

        // Ignore taps on UI buttons, sliders and input fields.
        if (EventSystem.current != null)
        {
            bool touchingUI = isTouch
                ? EventSystem.current.IsPointerOverGameObject(pointerId)
                : EventSystem.current.IsPointerOverGameObject();

            if (touchingUI)
                return;
        }

        if (raycastManager == null || visualizerPrefab == null)
        {
            Debug.LogError(
                "Assign AR Raycast Manager and Visualizer Prefab in the Inspector."
            );
            return;
        }

        // Detect a point on a tracked AR plane.
        if (!raycastManager.Raycast(
                screenPosition,
                Hits,
                TrackableType.PlaneWithinPolygon))
        {
            Debug.Log("No detected AR plane at this screen position.");
            return;
        }

        Pose hitPose = Hits[0].pose;

        Vector3 placementPosition =
            hitPose.position + hitPose.up * surfaceOffset;

        // Create the coin for the first placement.
        if (placedVisualizer == null)
        {
            placedVisualizer = Instantiate(
                visualizerPrefab,
                placementPosition,
                hitPose.rotation
            );

            placedVisualizer.name = "PlacedDebtVisualizer";
        }
        // Subsequent valid taps reposition the same coin.
        else if (allowReposition)
        {
            placedVisualizer.transform.SetPositionAndRotation(
                placementPosition,
                hitPose.rotation
            );
        }
        else
        {
            return;
        }

        // Connect the newly placed coin to the calculation bridge.
        if (bridge != null)
        {
            bridge.visualizerObject = placedVisualizer;
            bridge.ResolveVisualizer();

            // Apply the current loan burden and risk to the placed coin.
            bridge.Recalculate();

            Debug.Log("DebtSight coin placed and connected to the bridge.");
        }
        else
        {
            Debug.LogWarning(
                "Coin placed, but DebtSightBridge is not assigned."
            );
        }
    }

    private bool TryGetPointerDown(
        out Vector2 screenPosition,
        out int pointerId,
        out bool isTouch)
    {
        screenPosition = Vector2.zero;
        pointerId = -1;
        isTouch = false;

        // Android touchscreen input.
        if (Touchscreen.current != null &&
            Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
        {
            screenPosition =
                Touchscreen.current.primaryTouch.position.ReadValue();

            pointerId =
                Touchscreen.current.primaryTouch.touchId.ReadValue();

            isTouch = true;
            return true;
        }

        // Mouse input for testing in the Unity Editor.
        if (Mouse.current != null &&
            Mouse.current.leftButton.wasPressedThisFrame)
        {
            screenPosition = Mouse.current.position.ReadValue();
            return true;
        }

        return false;
    }
}