// In DecisionLogger.cs

using UnityEngine;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Linq; // Required for Linq

public class DecisionLogger : MonoBehaviour
{
    private StreamWriter writer;
    private string path;

    void Awake()
    {
        string runId = "DefaultRun";
        string[] args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--run-id" && i + 1 < args.Length)
            {
                runId = args[i + 1];
                break;
            }
        }

        string dirPath = $"results/{runId}";
        Directory.CreateDirectory(dirPath);
        this.path = $"{dirPath}/full_decision_log.csv";

        writer = new StreamWriter(path, false);

        // Define the new, more detailed headers for our CSV file
        string[] headers = {
            "SimTime", "ChosenActionIndex",
            "ChosenTask_Details",
            "Full_Task_Menu (Sorted by Duration)",
            "Full_Observation_Vector"
        };
        writer.WriteLine(string.Join(",", headers));
        writer.Flush();

        Debug.Log($"DecisionLogger initialized. Logging EVERY decision to: {path}");
    }

    // The new Log method that accepts the full list of tasks and observations
    public void LogFullDecision(
        float simTime,
        int chosenActionIndex,
        List<Task> sortedTasks,
        List<float> observationVector)
    {
        if (writer == null || sortedTasks.Count == 0) return;

        // --- 1. Get Details of the Chosen Task ---
        string chosenTaskDetails = "N/A";
        if (chosenActionIndex < sortedTasks.Count)
        {
            var task = sortedTasks[chosenActionIndex];
            float waitTime = simTime - task.CreationTime;
            chosenTaskDetails = $"Loc:{task.LocationNode.NodeId}_Dur:{task.Duration:F1}_Wait:{waitTime:F1}";
        }

        // --- 2. Format the entire list of available tasks into a single string ---
        var taskMenuBuilder = new StringBuilder();
        foreach (var task in sortedTasks)
        {
            float waitTime = simTime - task.CreationTime;
            taskMenuBuilder.Append($"[Loc:{task.LocationNode.NodeId}, Dur:{task.Duration:F1}, Wait:{waitTime:F1}];");
        }

        // --- 3. Format the entire observation vector into a single string ---
        string observationString = string.Join(" ", observationVector.Select(o => o.ToString("F2")));

        // --- 4. Write everything to the file ---
        string[] values = {
            simTime.ToString("F1"),
            chosenActionIndex.ToString(),
            chosenTaskDetails,
            taskMenuBuilder.ToString(),
            "\"" + observationString + "\"" // Enclose vector in quotes to handle the spaces
        };

        writer.WriteLine(string.Join(",", values));
        writer.Flush();
    }

    void OnApplicationQuit()
    {
        if (writer != null)
        {
            writer.Close();
        }
    }
}