
using UnityEngine;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Globalization;

public class Server
{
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
        listener = new TcpListener(
            IPAddress.Loopback,
            port
        );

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
                TcpClient client =
                    listener.AcceptTcpClient();

                lock (clientsLock)
                {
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
            {
                byte[] buffer = new byte[8192];
                StringBuilder pending = new StringBuilder();

                while (running)
                {
                    int bytesRead = stream.Read(
                        buffer,
                        0,
                        buffer.Length
                    );

                    if (bytesRead <= 0)
                        break;

                    pending.Append(
                        Encoding.UTF8.GetString(
                            buffer,
                            0,
                            bytesRead
                        )
                    );

                    string accumulated = pending.ToString();
                    int newlineIndex;

                    while (
                        (newlineIndex = accumulated.IndexOf('\n'))
                        >= 0
                    )
                    {
                        string message = accumulated
                            .Substring(0, newlineIndex)
                            .Trim();

                        accumulated = accumulated.Substring(
                            newlineIndex + 1
                        );

                        if (!string.IsNullOrEmpty(message))
                        {
                            unityMain.UpdateTrackingData(message);

                            byte[] response =
                                Encoding.UTF8.GetBytes("ACK");

                            stream.Write(
                                response,
                                0,
                                response.Length
                            );
                        }
                    }

                    pending.Clear();
                    pending.Append(accumulated);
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
            {
                client?.Close();
            }

            clients.Clear();
        }
    }
}

public class test : MonoBehaviour
{
    [Header("Tracking Parameters")]
    public GameObject jointPrefab;
    public float movementScale = 0.02f;
    public float depthScale = 1f;
    public float smoothSpeed = 25f;

    [Header("Line Configuration")]
    public Material lineMaterial;
    public float lineWidth = 0.05f;
    public Color lineColor = Color.green;

    private Server server;

    private string latestMessage = "";
    private readonly object queueLock = new object();

    private Dictionary<string, Transform> spawnedJoints =
        new Dictionary<string, Transform>();

    private List<Tuple<string, string>> boneConnections =
        new List<Tuple<string, string>>();

    private Dictionary<string, LineRenderer> activeBones =
        new Dictionary<string, LineRenderer>();

    private HashSet<string> allowedJoints =
        new HashSet<string>()
        {
            "Right Shoulder",
            "Right Hip",
            "Right Knee",
            "Right Ankle",
            "Right Heel",
            "Right Foot Index"
        };

    private void Start()
    {
        DefineSkeletonConnections();

        server = new Server(this);
        server.Start(5000);
    }

    private void DefineSkeletonConnections()
    {
        boneConnections.Clear();

        boneConnections.Add(
            Tuple.Create("Right Shoulder", "Right Hip")
        );

        boneConnections.Add(
            Tuple.Create("Right Hip", "Right Knee")
        );

        boneConnections.Add(
            Tuple.Create("Right Knee", "Right Ankle")
        );

        boneConnections.Add(
            Tuple.Create("Right Ankle", "Right Heel")
        );

        boneConnections.Add(
            Tuple.Create("Right Ankle", "Right Foot Index")
        );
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
        string localCopy;

        lock (queueLock)
        {
            localCopy = latestMessage;
        }

        if (string.IsNullOrEmpty(localCopy))
            return;

        try
        {
            string clean = localCopy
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

                // Ignore any unwanted joints.
                if (!allowedJoints.Contains(jointName))
                    continue;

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

                Vector3 targetPosition = new Vector3(
                    x * movementScale,
                    y * movementScale,
                    z * depthScale
                );

                if (!spawnedJoints.ContainsKey(jointName))
                {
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
        catch (Exception e)
        {
            Debug.LogWarning(
                "Tracking data parsing error: " + e.Message
            );
        }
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
