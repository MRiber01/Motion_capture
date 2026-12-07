using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RawImage), typeof(AspectRatioFitter), typeof(RectMask2D))]
public class WebcamFeed : MonoBehaviour
{
    [SerializeField] private FootJointContacts footJointContacts;

    private RawImage image;
    private AspectRatioFitter aspectFitter;
    private PoseOverlay overlay;
    private Texture2D texture;

    private void Awake()
    {
        image = GetComponent<RawImage>();
        aspectFitter = GetComponent<AspectRatioFitter>();
        texture = new Texture2D(2, 2, TextureFormat.RGB24, false);
        image.texture = texture;
        image.enabled = false;

        GameObject overlayObject = new GameObject(
            "Pose Overlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(PoseOverlay));
        overlay = overlayObject.GetComponent<PoseOverlay>();
        overlay.raycastTarget = false;
        overlay.FootContacts = footJointContacts;
        RectTransform overlayRect = overlay.rectTransform;
        overlayRect.SetParent(image.rectTransform, false);
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = Vector2.zero;
        overlayRect.offsetMax = Vector2.zero;
    }

    public void ShowFrame(
        PoseFrame frame,
        HashSet<string> allowedJoints,
        IReadOnlyList<Tuple<string, string>> bones,
        Color color)
    {
        if (string.IsNullOrEmpty(frame.frame) || !texture.LoadImage(Convert.FromBase64String(frame.frame)))
            return;

        float aspectRatio = (float)texture.width / texture.height;
        if (aspectRatio != aspectFitter.aspectRatio)
            aspectFitter.aspectRatio = aspectRatio;

        image.enabled = true;
        overlay.SetPose(frame.joints, allowedJoints, bones, color);
        if (footJointContacts != null && footJointContacts.isActiveAndEnabled)
            footJointContacts.SetPose(frame.joints, image.rectTransform);
    }

    internal static Vector2 ImageToLocalPoint(Rect rect, Vector2 point)
    {
        // MediaPipe starts at the top-left of the mirrored image. Unity UI's Y axis points up.
        return new Vector2(rect.xMin + point.x * rect.width, rect.yMax - point.y * rect.height);
    }

    public void ClearPose()
    {
        overlay.ClearPose();
    }

    private void OnEnable()
    {
        if (footJointContacts != null)
            footJointContacts.ContactsChanged += RefreshOverlay;
    }

    private void OnDisable()
    {
        if (footJointContacts != null)
        {
            footJointContacts.ContactsChanged -= RefreshOverlay;
            footJointContacts.ClearPose();
        }
    }

    private void RefreshOverlay()
    {
        if (overlay != null)
            overlay.SetVerticesDirty();
    }

    private void OnDestroy()
    {
        Destroy(texture);
        if (overlay != null)
            Destroy(overlay.gameObject);
    }
}
