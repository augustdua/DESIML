using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using System.Collections;

public class MachineAgent : MonoBehaviour
{
    [Tooltip("The logical node in the simulation that this agent controls.")]
    public BaseNode controlledNode;
    private RLManager rlManager;
    private PythonCommunicator communicator;

    // Action/Obs constants
    private const int NUM_PART_TYPE_ACTIONS = 6;
    private const int DO_NOTHING_ACTION_INDEX = 6;
    private const int EXPECTED_OBSERVATION_SIZE = 13;

    private bool _waitingForDecision = false;
    private float requestStartTime;
    private const float MAX_WAIT_REAL = 15f;

    // --- MODIFIED: Initialization is moved from Awake() to Start() ---
    void Start()
    {
        // Initialization is moved to Start() to guarantee that RLManager.Instance is ready.
        rlManager = RLManager.Instance;
        if (rlManager == null)
        {
            Debug.LogError($"MachineAgent on {gameObject.name} could not find the RLManager singleton. Disabling agent.", this);
            this.enabled = false;
            return;
        }

        communicator = FindFirstObjectByType<PythonCommunicator>();
        if (communicator == null)
        {
            Debug.LogError($"MachineAgent on {gameObject.name} could not find the PythonCommunicator. Disabling agent.", this);
            this.enabled = false;
        }
    }

    public void EpisodeBegin()
    {
        _waitingForDecision = false;
    }

    public void RequestDecisionFromAgent()
    {
        // This check prevents the NullReferenceException if initialization failed.
        if (!this.enabled) return;

        if (controlledNode.IsServerBusy || controlledNode.GetQueueContents().Count == 0 || _waitingForDecision)
        {
            return;
        }

        _waitingForDecision = true;
        rlManager.IncrementPendingRequests();
        requestStartTime = Time.time;
        StartCoroutine(GetActionFromPython());
    }

    private IEnumerator GetActionFromPython()
    {
        float[] obs = CollectObservations();
        int action = -1;
        bool gotAction = false;

        yield return communicator.GetAction(obs, (receivedAction) => {
            action = receivedAction;
            gotAction = true;
        });

        while (!gotAction)
        {
            if (Time.time - requestStartTime > MAX_WAIT_REAL)
            {
                action = DO_NOTHING_ACTION_INDEX;
                gotAction = true;
                AddReward(-1.0f); // Penalty for timeout
                break;
            }
            yield return null;
        }

        if (action == -1) action = DO_NOTHING_ACTION_INDEX;

        float reward = CalculateImmediateReward(action, obs, out bool isValidAction);

        if (isValidAction && action != DO_NOTHING_ACTION_INDEX)
        {
            ProcessAction(action);
            controlledNode.TryStartProcessing(rlManager.simulationEngine.CurrentTime);
        }
        else if (!isValidAction && controlledNode.GetQueueContents().Count > 0)
        {
            controlledNode.simulator.ScheduleEvent(new Event(rlManager.simulationEngine.CurrentTime, "INTERNAL_PROCESS_CHECK", null, controlledNode.NodeId));
        }

        float[] nextObs = CollectObservations();
        bool done = false;
        communicator.SendStep(obs, action, reward, nextObs, done);

        _waitingForDecision = false;
        rlManager.DecrementPendingRequests();
    }

    // In MachineAgent.cs

    private float CalculateImmediateReward(int action, float[] obs, out bool isValid)
    {
        isValid = true; // Default to valid

        float currentTime = rlManager.simulationEngine.CurrentTime;

        if (action == DO_NOTHING_ACTION_INDEX)
        {
            bool queueWasNotEmpty = false;
            for (int i = 1; i <= NUM_PART_TYPE_ACTIONS; i++) { if (obs[i] > 0) { queueWasNotEmpty = true; break; } }
            return queueWasNotEmpty ? -0.1f : 0.0f;
        }

        var partTypes = rlManager.GetPartTypes();
        if (action < 0 || action >= partTypes.Count)
        {
            isValid = false;
            return -1.0f;
        }

        // --- NEW DETAILED SIMLOGGER LOGGING ---
        SimLogger.Log(currentTime, "--- [REWARD DEBUG] ---");
        SimLogger.Log(currentTime, $"[REWARD DEBUG] Action Received: {action}");
        SimLogger.Log(currentTime, $"[REWARD DEBUG] Observation Snapshot: [{string.Join(", ", obs)}]");

        var chosenPartName = partTypes[action].Name;
        SimLogger.Log(currentTime, $"[REWARD DEBUG] Action {action} corresponds to Part Type: '{chosenPartName}'");

        int obsIndex = action + 1;
        int partCountInObs = (int)obs[obsIndex];
        SimLogger.Log(currentTime, $"[REWARD DEBUG] Checking obs array at index {obsIndex}. Found count: {partCountInObs}");

        bool partWasInQueue = partCountInObs > 0;
        SimLogger.Log(currentTime, $"[REWARD DEBUG] Decision: Was the part in the queue based on the observation? -> {partWasInQueue}");
        // --- END DEBUG LOGGING ---

        if (!partWasInQueue)
        {
            isValid = false;
            SimLogger.Log(currentTime, "[REWARD DEBUG] [ERROR] BUG: Condition for -1.0 reward was met, but shouldn't have been based on the logs above!");
            SimLogger.Log(currentTime, $"[REWARD] Penalty for invalid action on {controlledNode.NodeId}: Chose Part Type {action} but it wasn't in the queue at the time of decision.");
            return -1.0f;
        }

        // Reward for a VALID action (can be negative due to congestion)
        float reward = 1.0f;
        int downstreamQueueLength = GetDownstreamQueueCountForPartType(chosenPartName);
        float congestionPenalty = downstreamQueueLength * 0.2f;
        reward -= congestionPenalty;

        SimLogger.Log(currentTime, $"[REWARD] For {controlledNode.NodeId} choosing {chosenPartName}: Base(+1.0) - Congestion({congestionPenalty:F2}) = {reward:F2}");
        return reward;
    }

    private float[] CollectObservations()
    {
        float[] obs = new float[EXPECTED_OBSERVATION_SIZE];
        if (controlledNode == null || rlManager == null) return obs;

        var myQueue = controlledNode.GetQueueContents();
        obs[0] = controlledNode.IsServerBusy ? 1f : 0f;

        var partTypes = rlManager.GetPartTypes();
        for (int i = 0; i < NUM_PART_TYPE_ACTIONS; i++)
        {
            if (i < partTypes.Count)
            {
                var partType = partTypes[i];
                obs[i + 1] = myQueue.Count(e => e.TypeName == partType.Name);
                obs[i + 7] = GetDownstreamQueueCountForPartType(partType.Name);
            }
        }
        return obs;
    }

    private void ProcessAction(int actionIndex)
    {
        var allPartTypes = rlManager.GetPartTypes();
        if (allPartTypes != null && actionIndex < allPartTypes.Count)
        {
            string selectedPartType = allPartTypes[actionIndex].Name;
            controlledNode.SetNextPartToProcess(selectedPartType);
        }
    }

    private int GetDownstreamQueueCountForPartType(string partTypeName)
    {
        if (rlManager?.simulationEngine == null || controlledNode == null) return 0;

        var partType = rlManager.GetPartTypes()?.FirstOrDefault(t => t.Name == partTypeName);
        if (partType?.ProcessPlan == null) return 0;

        int currentIndex = partType.ProcessPlan.IndexOf(controlledNode.NodeId);
        if (currentIndex < 0 || currentIndex >= partType.ProcessPlan.Count - 1) return 0;

        string nextNodeId = partType.ProcessPlan[currentIndex + 1];
        var nextNode = rlManager.GetNode(nextNodeId);

        return nextNode?.GetQueueContents()?.Count(e => e.TypeName == partTypeName) ?? 0;
    }

    // This method is called by the RLManager to give team rewards
    public void AddReward(float value)
    {
        // In a more complex scenario, you might accumulate rewards here
        // before sending them to Python. For now, it can remain empty
        // as our rewards are sent directly in the SendStep call.
    }
}