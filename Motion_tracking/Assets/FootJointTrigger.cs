using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
public sealed class FootJointTrigger : MonoBehaviour
{
    private readonly HashSet<Collider> contacts = new HashSet<Collider>();
    private readonly List<Collider> invalidContacts = new List<Collider>();
    private FootJointContacts owner;
    private Rigidbody body;
    private SphereCollider sphere;
    private string joint;

    public bool IsTouching => contacts.Count > 0;

    internal void Initialize(FootJointContacts tracker, string jointName, float radius)
    {
        owner = tracker;
        joint = jointName;
        body = GetComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        sphere = GetComponent<SphereCollider>();
        sphere.isTrigger = true;
        sphere.radius = radius;
        sphere.enabled = false;
    }

    internal void MoveTo(Vector3 position)
    {
        if (!isActiveAndEnabled)
            return;

        if (sphere.enabled)
        {
            body.MovePosition(position);
            return;
        }

        body.position = position;
        sphere.enabled = true;
    }

    internal void Suspend()
    {
        sphere.enabled = false;
        if (contacts.Count == 0)
            return;

        // Unity may omit exit callbacks when the trigger or target is disabled.
        var ended = new List<Collider>(contacts);
        contacts.Clear();
        foreach (Collider other in ended)
            owner.NotifyExited(joint, other);
    }

    private void FixedUpdate()
    {
        foreach (Collider other in contacts)
        {
            if (other == null || !other.enabled || !other.gameObject.activeInHierarchy)
                invalidContacts.Add(other);
        }

        foreach (Collider other in invalidContacts)
        {
            if (contacts.Remove(other))
                owner.NotifyExited(joint, other);
        }

        invalidContacts.Clear();
    }

    private void OnDisable()
    {
        if (sphere != null)
            Suspend();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (sphere.enabled && other.GetComponent<FootJointTrigger>() == null && contacts.Add(other))
            owner.NotifyEntered(joint, other);
    }

    private void OnTriggerExit(Collider other)
    {
        if (contacts.Remove(other))
            owner.NotifyExited(joint, other);
    }
}
