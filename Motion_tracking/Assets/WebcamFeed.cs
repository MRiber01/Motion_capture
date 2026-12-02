using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RawImage))]
public class WebcamFeed : MonoBehaviour
{
    public int deviceIndex = 0;
    public int requestedWidth = 1280;
    public int requestedHeight = 720;
    public int requestedFPS = 30;

    private WebCamTexture webcamTexture;

    void Start()
    {
        WebCamDevice[] devices = WebCamTexture.devices;

        if (devices.Length == 0)
        {
            Debug.LogWarning("No webcam detected.");
            return;
        }

        // Logs all available cameras so you can easily find your OBS/virtual cam index
        for (int i = 0; i < devices.Length; i++)
        {
            Debug.Log($"Camera [{i}]: {devices[i].name}");
        }

        int index = Mathf.Clamp(deviceIndex, 0, devices.Length - 1);
        webcamTexture = new WebCamTexture(
            devices[index].name,
            requestedWidth,
            requestedHeight,
            requestedFPS
        );

        GetComponent<RawImage>().texture = webcamTexture;
        webcamTexture.Play();
    }

    void OnDestroy()
    {
        if (webcamTexture != null && webcamTexture.isPlaying)
        {
            webcamTexture.Stop();
        }
    }
}
