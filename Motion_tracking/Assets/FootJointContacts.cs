using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

[DisallowMultipleComponent]
public sealed class FootJointContacts : MonoBehaviour
{
    [Serializable]
    public sealed class ContactEvent : UnityEvent<string, Collider> { }

    private static readonly string[] JointNames =
    {
        "Left Ankle", "Left Heel", "Left Foot Index",
        "Right Ankle", "Right Heel", "Right Foot Index"
    };

    [SerializeField] private Camera collisionCamera;
    [Tooltip("Distance from the camera to the plane where the foot triggers move.")]
    [SerializeField, Min(0.1f)] private float planeDistance = 10f;
    [SerializeField, Min(0.01f)] private float jointRadius = 0.18f;
    [SerializeField] private ContactEvent contactEntered = new ContactEvent();
    [SerializeField] private ContactEvent contactExited = new ContactEvent();

    private readonly Dictionary<string, FootJointTrigger> triggers = new Dictionary<string, FootJointTrigger>();
    private readonly Dictionary<string, Vector2> positions = new Dictionary<string, Vector2>();
    private RectTransform preview;
    private Camera previewCamera;
    private float lastFrameTime;

    public ContactEvent ContactEntered => contactEntered;
    public ContactEvent ContactExited => contactExited;
    internal event Action ContactsChanged;

    private void Awake()
    {
        if (collisionCamera == null)
            collisionCamera = Camera.main;

        foreach (string joint in JointNames)
        {
            var triggerObject = new GameObject(joint + " Trigger",
                typeof(Rigidbody), typeof(SphereCollider), typeof(FootJointTrigger));
            triggerObject.transform.SetParent(transform, false);
            triggerObject.layer = gameObject.layer;
            var trigger = triggerObject.GetComponent<FootJointTrigger>();
            trigger.Initialize(this, joint, jointRadius);
            triggers.Add(joint, trigger);
        }
    }

    internal void SetPose(PoseLandmark[] landmarks, RectTransform image)
    {
        if (preview != image)
        {
            preview = image;
            Canvas canvas = image.GetComponentInParent<Canvas>().rootCanvas;
            previewCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        }

        lastFrameTime = Time.unscaledTime;
        positions.Clear();
        foreach (PoseLandmark landmark in landmarks)
        {
            if (landmark != null && landmark.IsVisible && triggers.ContainsKey(landmark.name) &&
                landmark.x >= 0f && landmark.x <= 1f && landmark.y >= 0f && landmark.y <= 1f)
            {
                positions[landmark.name] = new Vector2(landmark.x, landmark.y);
            }
        }
    }

    public bool IsTouching(string joint)
    {
        return triggers.TryGetValue(joint, out FootJointTrigger trigger) && trigger.IsTouching;
    }

    private void FixedUpdate()
    {
        if (preview == null || collisionCamera == null || Time.unscaledTime - lastFrameTime > 0.4f)
        {
            ClearPose();
            return;
        }

        foreach (var pair in triggers)
        {
            if (!positions.TryGetValue(pair.Key, out Vector2 position))
            {
                pair.Value.Suspend();
                continue;
            }

            var localPoint = WebcamFeed.ImageToLocalPoint(preview.rect, position);
            var screenPoint = RectTransformUtility.WorldToScreenPoint(previewCamera, preview.TransformPoint(localPoint));
            var worldPoint = collisionCamera.ScreenToWorldPoint(new Vector3(screenPoint.x, screenPoint.y, planeDistance));
            pair.Value.MoveTo(worldPoint);
        }
    }

    internal void ClearPose()
    {
        positions.Clear();
        foreach (FootJointTrigger trigger in triggers.Values)
        {
            if (trigger != null)
                trigger.Suspend();
        }
    }

    internal void NotifyEntered(string joint, Collider other)
    {
        ContactsChanged?.Invoke();
        contactEntered.Invoke(joint, other);
    }

    internal void NotifyExited(string joint, Collider other)
    {
        ContactsChanged?.Invoke();
        contactExited.Invoke(joint, other);
    }

    private void OnDisable()
    {
        ClearPose();
    }
}
