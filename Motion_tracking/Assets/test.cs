
using UnityEngine;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine.InputSystem;


public class Server
{
    private static readonly byte[] Acknowledgment = Encoding.UTF8.GetBytes("ACK");
    private TcpListener listener;

    private readonly List<TcpClient> clients =
        new List<TcpClient>();

    private readonly object clientsLock = new object();

    private test unityMain;
    private volatile bool running;

    public Server(test mainScript)
    {
        unityMain = mainScript;
    }

    public void Start(int port)
    {
        listener = new TcpListener(IPAddress.Loopback, port);

        listener.Start();
        running = true;

        Debug.Log("Server started on port " + port);

        Thread acceptThread = new Thread(AcceptClients)
        {
            IsBackground = true
        };

        acceptThread.Start();
    }

    private void AcceptClients()
    {
        while (running)
        {
            try
            {
                TcpClient client = listener.AcceptTcpClient();

                lock (clientsLock)
                {
                    if (!running)
                    {
                        client.Close();
                        break;
                    }

                    clients.Add(client);
                }

                Debug.Log("Python client connected!");

                Thread clientThread = new Thread(
                    () => HandleClient(client)
                )
                {
                    IsBackground = true
                };

                clientThread.Start();
            }
            catch (SocketException)
            {
                if (!running)
                    break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
        }
    }

    private void HandleClient(TcpClient client)
    {
        try
        {
            using (NetworkStream stream = client.GetStream())
            using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
            {
                while (running && reader.ReadLine() is string message)
                {
                    if (string.IsNullOrWhiteSpace(message))
                        continue;

                    unityMain.UpdateTrackingData(message);
                    stream.Write(Acknowledgment, 0, Acknowledgment.Length);
                }
            }
        }
        catch (Exception e)
        {
            if (running)
                Debug.Log("Client disconnected: " + e.Message);
        }
        finally
        {
            client.Close();

            lock (clientsLock)
            {
                clients.Remove(client);
            }
        }
    }

    public void Stop()
    {
        running = false;

        listener?.Stop();

        lock (clientsLock)
        {
            foreach (TcpClient client in clients)
                client?.Close();

            clients.Clear();
        }
    }
}

public enum TrackingSide
{
    Right,
    Left
}

[Serializable]
public sealed class PoseFrame
{
    public string frame;
    public int width;
    public int height;
    public PoseLandmark[] joints;
}

[Serializable]
public sealed class PoseLandmark
{
    public string name;
    public float x;
    public float y;
    public float z;
    public float visibility;

    public bool IsVisible => visibility > 0.5f;
}

public class test : MonoBehaviour
{
    [Header("Tracking Parameters")]

    public GameObject jointPrefab;
    public float movementScale = 0.02f;
    public float depthScale = 0.02f;
    public float smoothSpeed = 25f;

    [Header("Video Feed")]
    [SerializeField] private WebcamFeed webcamFeed;

    [Header("Body Side Selection")]

    [Tooltip("Choose which side of the body to display.")]
    public TrackingSide displayedSide = TrackingSide.Right;

    [Header("Origin Calibration")]

    [Tooltip("Where the initial hip position should appear.")]
    public Vector3 skeletonOffset = Vector3.zero;

    [Tooltip("Press this key to recalibrate.")]
    public KeyCode recalibrateKey = KeyCode.R;

    [Header("Line Configuration")]

    public Material lineMaterial;
    public float lineWidth = 0.05f;
    public Color lineColor = Color.green;

    private Server server;

    private string latestMessage = "";
    private readonly object queueLock = new object();

    private Vector3 initialHipPosition;
    private bool isCalibrated = false;

    private TrackingSide previousSide;

    private readonly Dictionary<string, Transform> spawnedJoints =
        new Dictionary<string, Transform>();

    private readonly Dictionary<string, LineRenderer> activeBones =
        new Dictionary<string, LineRenderer>();

    private readonly List<Tuple<string, string>> boneConnections =
        new List<Tuple<string, string>>();

    private readonly HashSet<string> allowedJoints =
        new HashSet<string>();

    private void Start()
    {
        previousSide = displayedSide;

        ConfigureTrackingSide();

        server = new Server(this);
        server.Start(5000);
    }

    private void ConfigureTrackingSide()
    {
        allowedJoints.Clear();
        boneConnections.Clear();

        string side = displayedSide.ToString();

        allowedJoints.Add(side + " Shoulder");
        allowedJoints.Add(side + " Hip");
        allowedJoints.Add(side + " Knee");
        allowedJoints.Add(side + " Ankle");
        allowedJoints.Add(side + " Heel");
        allowedJoints.Add(side + " Foot Index");

        boneConnections.Add(
            Tuple.Create(side + " Shoulder", side + " Hip")
        );

        boneConnections.Add(
            Tuple.Create(side + " Hip", side + " Knee")
        );

        boneConnections.Add(
            Tuple.Create(side + " Knee", side + " Ankle")
        );

        boneConnections.Add(
            Tuple.Create(side + " Ankle", side + " Heel")
        );

        boneConnections.Add(
            Tuple.Create(side + " Ankle", side + " Foot Index")
        );

        Debug.Log("Tracking side configured: " + side);
    }

    private void SwitchTrackingSide()
    {
        if (webcamFeed != null)
            webcamFeed.ClearPose();

        // Remove joints belonging to the previous side.
        foreach (Transform joint in spawnedJoints.Values)
        {
            if (joint != null)
                Destroy(joint.gameObject);
        }

        spawnedJoints.Clear();

        // Remove the previous side's bones.
        foreach (LineRenderer bone in activeBones.Values)
        {
            if (bone != null)
                Destroy(bone.gameObject);
        }

        activeBones.Clear();

        ConfigureTrackingSide();

        // Recalibrate using the newly selected hip.
        isCalibrated = false;

        previousSide = displayedSide;

        Debug.Log("Switched tracking side to: " + displayedSide);
    }

    public void UpdateTrackingData(string message)
    {
        lock (queueLock)
        {
            latestMessage = message;
        }
    }

    private void Update()
    {
        if (displayedSide != previousSide)
            SwitchTrackingSide();

        if (webcamFeed == null && Keyboard.current != null &&
            Keyboard.current.rKey.wasPressedThisFrame)
        {
            isCalibrated = false;
            Debug.Log("Skeleton recalibration requested.");
        }

        string message;
        lock (queueLock)
        {
            message = latestMessage;
            latestMessage = "";
        }

        if (string.IsNullOrEmpty(message))
            return;

        try
        {
            PoseFrame frame = JsonUtility.FromJson<PoseFrame>(message);
            if (frame?.joints == null)
            {
                if (webcamFeed == null)
                    ApplyWorldPose(ParseTrackingData(message));

                return;
            }

            if (webcamFeed != null)
            {
                webcamFeed.ShowFrame(frame, allowedJoints, boneConnections, lineColor);
                return;
            }

            var receivedJoints = new Dictionary<string, Vector3>();
            foreach (PoseLandmark joint in frame.joints)
            {
                receivedJoints[joint.name] = new Vector3(
                    (int)(joint.x * frame.width), (int)((1f - joint.y) * frame.height), joint.z);
            }

            ApplyWorldPose(receivedJoints);
        }
        catch (Exception e)
        {
            Debug.LogWarning("Tracking frame could not be read: " + e.Message);
        }
    }

    private void ApplyWorldPose(Dictionary<string, Vector3> receivedJoints)
    {
        string hipName = displayedSide + " Hip";

        if (!receivedJoints.ContainsKey(hipName))
            return;

        // Save the initial hip position only once.
        if (!isCalibrated)
        {
            initialHipPosition = receivedJoints[hipName];
            isCalibrated = true;

            Debug.Log(
                "Calibrated " + hipName +
                " at " + initialHipPosition
            );
        }

        foreach (var joint in receivedJoints)
        {
            string jointName = joint.Key;

            if (!allowedJoints.Contains(jointName))
                continue;

            Vector3 centeredPosition =
                joint.Value - initialHipPosition;

            Vector3 targetPosition = new Vector3(
                centeredPosition.x * movementScale,
                centeredPosition.y * movementScale,
                centeredPosition.z * depthScale
            );

            targetPosition += skeletonOffset;

            if (!spawnedJoints.ContainsKey(jointName))
            {
                if (jointPrefab == null)
                {
                    Debug.LogError(
                        "Joint Prefab is not assigned!"
                    );
                    return;
                }

                GameObject obj = Instantiate(
                    jointPrefab,
                    targetPosition,
                    Quaternion.identity
                );

                obj.name = jointName;
                obj.transform.parent = transform;

                spawnedJoints[jointName] = obj.transform;
            }
            else
            {
                spawnedJoints[jointName].position =
                    Vector3.Lerp(
                        spawnedJoints[jointName].position,
                        targetPosition,
                        Mathf.Clamp01(
                            Time.deltaTime * smoothSpeed
                        )
                    );
            }
        }

        DrawSkeletonBones();
    }

    private Dictionary<string, Vector3> ParseTrackingData(
        string message
    )
    {
        Dictionary<string, Vector3> joints =
            new Dictionary<string, Vector3>();

        string clean = message
            .Replace("{", "")
            .Replace("}", "")
            .Replace("\"", "");

        string[] entries = clean.Split(
            new string[] { "]," },
            StringSplitOptions.RemoveEmptyEntries
        );

        foreach (string entry in entries)
        {
            string[] parts = entry.Split(':');

            if (parts.Length < 2)
                continue;

            string jointName = parts[0].Trim();

            string coordsRaw = parts[1]
                .Replace("[", "")
                .Replace("]", "")
                .Trim();

            string[] axis = coordsRaw.Split(',');

            if (axis.Length < 3)
                continue;

            float x = float.Parse(
                axis[0],
                CultureInfo.InvariantCulture
            );

            float y = float.Parse(
                axis[1],
                CultureInfo.InvariantCulture
            );

            float z = float.Parse(
                axis[2],
                CultureInfo.InvariantCulture
            );

            joints[jointName] = new Vector3(x, y, z);
        }

        return joints;
    }

    private void DrawSkeletonBones()
    {
        foreach (var connection in boneConnections)
        {
            string jointA = connection.Item1;
            string jointB = connection.Item2;

            if (
                !spawnedJoints.ContainsKey(jointA) ||
                !spawnedJoints.ContainsKey(jointB)
            )
                continue;

            string boneKey = jointA + "_" + jointB;

            Vector3 posA = spawnedJoints[jointA].position;
            Vector3 posB = spawnedJoints[jointB].position;

            if (!activeBones.ContainsKey(boneKey))
            {
                GameObject boneObj = new GameObject(
                    "Bone_" + boneKey
                );

                boneObj.transform.parent = transform;

                LineRenderer lr =
                    boneObj.AddComponent<LineRenderer>();

                lr.positionCount = 2;
                lr.useWorldSpace = true;

                lr.startWidth = lineWidth;
                lr.endWidth = lineWidth;

                lr.startColor = lineColor;
                lr.endColor = lineColor;

                if (lineMaterial != null)
                {
                    lr.material = lineMaterial;
                }
                else
                {
                    lr.material = new Material(
                        Shader.Find("Sprites/Default")
                    );
                }

                activeBones[boneKey] = lr;
            }

            activeBones[boneKey].SetPosition(0, posA);
            activeBones[boneKey].SetPosition(1, posB);
        }
    }

    private void OnApplicationQuit()
    {
        server?.Stop();
    }

    private void OnDestroy()
    {
        server?.Stop();
    }
}
