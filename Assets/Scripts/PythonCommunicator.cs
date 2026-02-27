// PythonCommunicator.cs (no changes needed, as it's already fire-and-forget for SendStep)
using UnityEngine;
using UnityEngine.Networking;
using System.Collections;
using System.Collections.Generic;  // For List<>
using System.Text;
using System;

public class PythonCommunicator : MonoBehaviour
{
    public string serverUrl = "http://127.0.0.1:5000";  // Local Flask server

    private List<UnityWebRequest> activeRequests = new List<UnityWebRequest>();  // Declared at class level for managing active requests

    // Get action from Python
    public IEnumerator GetAction(float[] obs, Action<int> callback)
    {
        if (Simulator.Instance == null || !Simulator.Instance.EnableRL)
        {
            callback(-1);
            yield break;
        }

        string json = JsonUtility.ToJson(new ObsData { obs = obs });
        byte[] body = Encoding.UTF8.GetBytes(json);

        using (UnityWebRequest req = new UnityWebRequest(serverUrl + "/get_action", "POST"))
        {
            req.uploadHandler = new UploadHandlerRaw(body);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");

            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError("Error getting action: " + req.error);
                callback(-1);  // Error/fallback (e.g., do nothing)
            }
            else
            {
                ActionResponse response = JsonUtility.FromJson<ActionResponse>(req.downloadHandler.text);
                callback(response.action);
            }
        }
    }

    // Send step data for training (fire-and-forget, non-blocking)
    public void SendStep(float[] obs, int action, float reward, float[] nextObs, bool done)
    {
        if (Simulator.Instance == null || !Simulator.Instance.EnableRL)
            return;

        // Prepare JSON data
        string jsonData = JsonUtility.ToJson(new StepData { obs = obs, action = action, reward = reward, next_obs = nextObs, done = done });
        byte[] postData = Encoding.UTF8.GetBytes(jsonData);

        UnityWebRequest request = new UnityWebRequest(serverUrl + "/send_step", "POST");
        request.uploadHandler = new UploadHandlerRaw(postData);
        request.downloadHandler = new DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type", "application/json");

        // Send without yielding - fire and forget
        request.SendWebRequest();

        // Add to the list for checking in Update
        activeRequests.Add(request);
    }

    void Start()
    {
        // If RL is not enabled, disable this entire MonoBehaviour
        if (Simulator.Instance == null || !Simulator.Instance.EnableRL)
            this.enabled = false;
    }

    void Update()
    {
        // If RL is disabled, skip all Python calls
        if (Simulator.Instance == null || !Simulator.Instance.EnableRL)
            return;

        for (int i = activeRequests.Count - 1; i >= 0; i--)
        {
            var req = activeRequests[i];
            if (req.isDone)
            {
                if (req.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogError($"SendStep error: {req.error}");  // Logging for diagnostics
                }
                else
                {
                    Debug.Log("SendStep success");  // Logging for success confirmation
                }
                req.Dispose();  // Prevent leaks
                activeRequests.RemoveAt(i);
            }
        }
    }

    // Reset request (updated to avoid obsolete warning)
    public IEnumerator ResetEnv(Action<float[]> callback)
    {
        if (Simulator.Instance == null || !Simulator.Instance.EnableRL)
        {
            callback(null);
            yield break;
        }

        // Use non-obsolete Post with body and content type
        using (UnityWebRequest req = UnityWebRequest.Post(serverUrl + "/reset", "{}", "application/json"))
        {
            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError("Error resetting: " + req.error);
                callback(null);
            }
            else
            {
                ResetResponse response = JsonUtility.FromJson<ResetResponse>(req.downloadHandler.text);
                callback(response.obs);
            }
        }
    }

    [System.Serializable] public class ObsData { public float[] obs; }
    [System.Serializable] public class ActionResponse { public int action; }
    [System.Serializable] public class StepData { public float[] obs; public int action; public float reward; public float[] next_obs; public bool done; }
    [System.Serializable] public class ResetResponse { public float[] obs; }
}