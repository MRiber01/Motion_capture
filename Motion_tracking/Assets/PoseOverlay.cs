using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class PoseOverlay : MaskableGraphic
{
    private const float JointRadiusFraction = 0.008f;
    private const float BoneWidthFraction = 0.004f;
    private const int JointSegments = 12;
    private static readonly Color32 ContactColor = new Color32(255, 170, 35, 255);

    private readonly Dictionary<string, Vector2> points = new Dictionary<string, Vector2>();
    private IReadOnlyList<Tuple<string, string>> bones = Array.Empty<Tuple<string, string>>();

    internal FootJointContacts FootContacts { get; set; }

    public void SetPose(
        PoseLandmark[] landmarks,
        HashSet<string> allowedJoints,
        IReadOnlyList<Tuple<string, string>> connections,
        Color poseColor)
    {
        points.Clear();
        foreach (PoseLandmark landmark in landmarks)
        {
            if (landmark != null && landmark.IsVisible && allowedJoints.Contains(landmark.name))
                points[landmark.name] = new Vector2(landmark.x, landmark.y);
        }

        bones = connections;
        color = poseColor;
        SetVerticesDirty();
    }

    public void ClearPose()
    {
        points.Clear();
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect rect = rectTransform.rect;
        float shortSide = Mathf.Min(rect.width, rect.height);
        float jointRadius = Mathf.Max(1.5f, shortSide * JointRadiusFraction);
        float boneHalfWidth = Mathf.Max(0.75f, shortSide * BoneWidthFraction * 0.5f);
        Color32 vertexColor = color;

        foreach (var bone in bones)
        {
            if (points.TryGetValue(bone.Item1, out Vector2 a) &&
                points.TryGetValue(bone.Item2, out Vector2 b))
            {
                AddBone(mesh, WebcamFeed.ImageToLocalPoint(rect, a), WebcamFeed.ImageToLocalPoint(rect, b),
                    boneHalfWidth, vertexColor);
            }
        }

        foreach (var point in points)
        {
            var jointColor = FootContacts != null && FootContacts.IsTouching(point.Key) ? ContactColor : vertexColor;
            AddJoint(mesh, WebcamFeed.ImageToLocalPoint(rect, point.Value), jointRadius, jointColor);
        }
    }

    private static void AddBone(VertexHelper mesh, Vector2 start, Vector2 end, float halfWidth, Color32 color)
    {
        Vector2 direction = (end - start).normalized;
        Vector2 normal = new Vector2(-direction.y, direction.x) * halfWidth;
        int index = mesh.currentVertCount;
        mesh.AddVert(start + normal, color, Vector2.zero);
        mesh.AddVert(end + normal, color, Vector2.zero);
        mesh.AddVert(end - normal, color, Vector2.zero);
        mesh.AddVert(start - normal, color, Vector2.zero);
        mesh.AddTriangle(index, index + 1, index + 2);
        mesh.AddTriangle(index, index + 2, index + 3);
    }

    private static void AddJoint(VertexHelper mesh, Vector2 center, float radius, Color32 color)
    {
        int index = mesh.currentVertCount;
        mesh.AddVert(center, color, Vector2.zero);

        for (int i = 0; i < JointSegments; i++)
        {
            float angle = i * 2f * Mathf.PI / JointSegments;
            Vector2 offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            mesh.AddVert(center + offset, color, Vector2.zero);
            mesh.AddTriangle(index, index + 1 + (i + 1) % JointSegments, index + 1 + i);
        }
    }
}
