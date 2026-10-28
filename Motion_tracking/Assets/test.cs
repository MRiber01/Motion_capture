using UnityEngine;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

public class Server
{
    private TcpListener listener;
    private List<TcpClient> clients = new List<TcpClient>();
    private test unityMain;

    public Server(test mainScript)
    {
        unityMain = mainScript;
    }

    public void Start(int port)
    {
        IPAddress ipAddress = IPAddress.Parse("127.0.0.1");
        listener = new TcpListener(ipAddress, port);
        listener.Start();   
        Debug.Log("Server Started on Localhost. Port: " + port);
        Thread acceptThread = new Thread(AcceptClients) { IsBackground = true };
        acceptThread.Start();
    }
    
    private void AcceptClients()
    {
        while(true)
        {
            try
            {
                TcpClient client = listener.AcceptTcpClient();
                clients.Add(client);
                Debug.Log("Python Client Connected!");

                Thread clientThread = new Thread(() => HandleClient(client)) { IsBackground = true };
                clientThread.Start();
            }
            catch (Exception) { break; }
        }
    }

    private void HandleClient(TcpClient client)
    {
        NetworkStream stream = client.GetStream();
        byte[] buffer = new byte[65536]; 
        int bytesRead;

        try
        {
            while ((bytesRead = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                string message = Encoding.UTF8.GetString(buffer, 0, bytesRead);
                unityMain.UpdateTrackingData(message);
                
                byte[] response = Encoding.UTF8.GetBytes("ACK");
                stream.Write(response, 0, response.Length);
            }
        }
        catch (Exception e) { Debug.Log("Client disconnected: " + e.Message); }
        finally
        {
            stream.Close();
            client.Close();
            clients.Remove(client);
        }
    }

    public void Stop()
    {
        listener?.Stop();
        foreach (var c in clients) c?.Close();
    }
}

public class test : MonoBehaviour
{
    [Header("Tracking Parameters")]
    public GameObject jointPrefab; 
    public float movementScale = 0.02f;
    public float smoothSpeed = 25f;

    [Header("Line Configurations")]
    public Material lineMaterial;
    public float lineWidth = 0.05f;
    public Color lineColor = Color.green;

    private Server server;
    private string latestMessage = "";
    private readonly object queueLock = new object();
    private Dictionary<string, Transform> spawnedJoints = new Dictionary<string, Transform>();
    
    // Structure to hold line data
    private List<Tuple<string, string>> boneConnections = new List<Tuple<string, string>>();
    private Dictionary<string, LineRenderer> activeBones = new Dictionary<string, LineRenderer>();

    private void Start()
    {
        DefineSkeletonConnections();
        server = new Server(this);
        server.Start(5000);
    }

    // Explicit structural mapping of the human skeletal connections
    private void DefineSkeletonConnections()
    {
        // Face Structure
        boneConnections.Add(new Tuple<string, string>("Left Eye", "Nose"));
        boneConnections.Add(new Tuple<string, string>("Right Eye", "Nose"));
        boneConnections.Add(new Tuple<string, string>("Left Eye", "Left Ear"));
        boneConnections.Add(new Tuple<string, string>("Right Eye", "Right Ear"));
        boneConnections.Add(new Tuple<string, string>("Mouth Left", "Mouth Right"));

        // Upper Torso & Arms
        boneConnections.Add(new Tuple<string, string>("Left Shoulder", "Right Shoulder"));
        boneConnections.Add(new Tuple<string, string>("Left Shoulder", "Left Elbow"));
        boneConnections.Add(new Tuple<string, string>("Left Elbow", "Left Wrist"));
        boneConnections.Add(new Tuple<string, string>("Right Shoulder", "Right Elbow"));
        boneConnections.Add(new Tuple<string, string>("Right Elbow", "Right Wrist"));

        // Lower Torso & Hips
        boneConnections.Add(new Tuple<string, string>("Left Shoulder", "Left Hip"));
        boneConnections.Add(new Tuple<string, string>("Right Shoulder", "Right Hip"));
        boneConnections.Add(new Tuple<string, string>("Left Hip", "Right Hip"));

        // Legs
        boneConnections.Add(new Tuple<string, string>("Left Hip", "Left Knee"));
        boneConnections.Add(new Tuple<string, string>("Left Knee", "Left Ankle"));
        boneConnections.Add(new Tuple<string, string>("Left Ankle", "Left Heel"));
        boneConnections.Add(new Tuple<string, string>("Left Ankle", "Left Foot Index"));
        boneConnections.Add(new Tuple<string, string>("Right Hip", "Right Knee"));
        boneConnections.Add(new Tuple<string, string>("Right Knee", "Right Ankle"));
        boneConnections.Add(new Tuple<string, string>("Right Ankle", "Right Heel"));
        boneConnections.Add(new Tuple<string, string>("Right Ankle", "Right Foot Index"));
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
        string localCopy = "";
        lock (queueLock)
        {
            localCopy = latestMessage;
        }

        if (string.IsNullOrEmpty(localCopy)) return;

        try
        {
            string clean = localCopy.Replace("{", "").Replace("}", "").Replace("\"", "");
            string[] entries = clean.Split(new string[] { "]," }, StringSplitOptions.RemoveEmptyEntries);

            foreach (var entry in entries)
            {
                string[] parts = entry.Split(':');
                if (parts.Length < 2) continue;

                string jointName = parts[0].Trim();
                string coordsRaw = parts[1].Replace("[", "").Replace("]", "").Trim();
                string[] axis = coordsRaw.Split(',');

                if (axis.Length >= 2)
                {
                    float x = float.Parse(axis[0], System.Globalization.CultureInfo.InvariantCulture);
                    float y = float.Parse(axis[1], System.Globalization.CultureInfo.InvariantCulture);
                    
                    Vector3 targetPosition = new Vector3(x, y, 0f) * movementScale;

                    if (!spawnedJoints.ContainsKey(jointName))
                    {
                        GameObject obj = Instantiate(jointPrefab, targetPosition, Quaternion.identity);
                        obj.name = jointName;
                        obj.transform.parent = this.transform;
                        spawnedJoints[jointName] = obj.transform;
                    }
                    else
                    {
                        spawnedJoints[jointName].position = Vector3.Lerp(
                            spawnedJoints[jointName].position, 
                            targetPosition, 
                            Time.deltaTime * smoothSpeed
                        );
                    }
                }
            }

            // After adjusting joint updates, render connections
            DrawSkeletonBones();
        }
        catch (Exception) { /* Bypass split latency frames gracefully */ }
    }

    private void DrawSkeletonBones()
    {
        foreach (var connection in boneConnections)
        {
            string jointA = connection.Item1;
            string jointB = connection.Item2;

            // Only overlay structural wire paths if both targets are present inside spatial coordinates mapping
            if (spawnedJoints.ContainsKey(jointA) && spawnedJoints.ContainsKey(jointB))
            {
                string boneKey = jointA + "_" + jointB;
                Vector3 posA = spawnedJoints[jointA].position;
                Vector3 posB = spawnedJoints[jointB].position;

                if (!activeBones.ContainsKey(boneKey))
                {
                    // Construct an un-parented structural rendering path engine profile instance
                    GameObject boneObj = new GameObject("Bone_" + boneKey);
                    boneObj.transform.parent = this.transform;
                    LineRenderer lr = boneObj.AddComponent<LineRenderer>();
                    
                    // Style structural line visual aesthetics profiles
                    lr.startWidth = lineWidth;
                    lr.endWidth = lineWidth;
                    lr.positionCount = 2;
                    lr.startColor = lineColor;
                    lr.endColor = lineColor;
                    
                    if (lineMaterial != null)
                        lr.material = lineMaterial;
                    else
                        lr.material = new Material(Shader.Find("Sprites/Default"));

                    activeBones[boneKey] = lr;
                }

                // Push positional vector matrix layout tracking changes into component properties elements 
                activeBones[boneKey].SetPosition(0, posA);
                activeBones[boneKey].SetPosition(1, posB);
            }
        }
    }

    private void OnApplicationQuit()
    {
        server?.Stop();
    }
}
