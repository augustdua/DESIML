using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;

public class RLManager : MonoBehaviour
{
    public static RLManager Instance { get; private set; }
    public SimulationEngine simulationEngine;
    public List<MachineAgent> allAgents = new List<MachineAgent>();
    public int pendingRequests = 0;

    private Dictionary<string, MachineAgent> agentMap = new Dictionary<string, MachineAgent>();
    private PythonCommunicator pythonComm;
    private bool isRLEnabled = false;

    private const float FINAL_PRODUCT_TEAM_REWARD = 20.0f;

    // In RLManager.cs
    void Awake()
    {
        // UPDATED: Replaced FindObjectOfType with FindFirstObjectByType
        var simulator = FindFirstObjectByType<Simulator>();
        isRLEnabled = simulator != null && simulator.EnableRL;
        if (!isRLEnabled) return;

        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        // UPDATED: Replaced FindObjectOfType with FindFirstObjectByType
        pythonComm = FindFirstObjectByType<PythonCommunicator>();

        // UPDATED: Replaced FindObjectsOfType with FindObjectsByType
        allAgents = FindObjectsByType<MachineAgent>(FindObjectsSortMode.None).ToList();

        foreach (var agent in allAgents)
        {
            var viz = agent.GetComponent<NodeVisualizer>();
            if (viz != null && !string.IsNullOrEmpty(viz.LogicalNodeId))
            {
                agentMap[viz.LogicalNodeId] = agent;
            }
        }

        simulationEngine = new SimulationEngine(simulator, true);
    }

    void Start()
    {
        if (!isRLEnabled) return;
        StartCoroutine(ResetEpisodeCoroutine());
    }

    void Update()
    {
        if (!isRLEnabled || simulationEngine == null || simulationEngine.IsDone) return;
        if (pendingRequests == 0)
        {
            simulationEngine.ProcessEventBatch();
        }
    }

    public void FinalProductCompleted()
    {
        if (!isRLEnabled) return;
        SimLogger.Log(simulationEngine.CurrentTime, $"[REWARD] Final Product Completed! Distributing +{FINAL_PRODUCT_TEAM_REWARD} team reward to all agents.");
        foreach (var agent in allAgents)
        {
            agent.AddReward(FINAL_PRODUCT_TEAM_REWARD);
        }
    }

    // --- METHOD WAS MISSING ---
    public MachineAgent GetAgentForNode(string nodeId)
    {
        if (!isRLEnabled) return null;
        agentMap.TryGetValue(nodeId, out var agent);
        return agent;
    }

    public void EndAllEpisodes(string reason = "Episode complete")
    {
        if (!isRLEnabled) return;
        Debug.Log($"[RLManager] *** ENDING ALL EPISODES *** Reason: {reason}");
        StartCoroutine(ResetEpisodeCoroutine());
    }

    private IEnumerator ResetEpisodeCoroutine()
    {
        if (!isRLEnabled) yield break;
        if (pythonComm != null)
        {
            float[] dummy = null;
            yield return pythonComm.ResetEnv(obs => dummy = obs);
        }
        simulationEngine.Reset();
        foreach (var agent in allAgents)
            agent?.EpisodeBegin(); // This line should now work
        simulationEngine.ProcessEventBatch();
    }

    public void IncrementPendingRequests() { if (isRLEnabled) pendingRequests++; }
    public void DecrementPendingRequests() { if (isRLEnabled) pendingRequests = Mathf.Max(0, pendingRequests - 1); }
    public List<EntityType> GetPartTypes() => isRLEnabled ? simulationEngine?.GetAvailableEntityTypes() ?? new List<EntityType>() : new List<EntityType>();
    public BaseNode GetNode(string nodeId) => isRLEnabled ? simulationEngine?.GetNodeById(nodeId) : null;
}