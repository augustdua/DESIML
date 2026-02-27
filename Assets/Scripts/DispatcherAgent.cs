using UnityEngine;
using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Sensors;
using System.Collections.Generic;
using System.Linq;

public class DispatcherAgent : Agent
{
    [Header("RL Configuration")]
    public bool enableRL = false;
    public DecisionLogger decisionLogger;

    private bool initialized = false;
    private bool episodeActive = false;
    private SimulationEngine simEngine;
    private Simulator simConfig;
    private int lastCompletedCount = 0;

    public override void Initialize()
    {
        simConfig = FindFirstObjectByType<Simulator>();
        initialized = true;
    }

    public override void OnEpisodeBegin()
    {
        if (!enableRL || !initialized) return;

        simEngine = new SimulationEngine(simConfig, true);
        episodeActive = true;
        lastCompletedCount = 0;

        Debug.Log("=== RL EPISODE STARTING ===");
        simEngine.ProcessEventBatch();
    }

    public override void CollectObservations(VectorSensor sensor)
    {
        if (simEngine == null)
        {
            for (int i = 0; i < 42; i++)
            {
                sensor.AddObservation(0f);
            }
            return;
        }

        sensor.AddObservation((float)simEngine.GetIdleWorkerCount());

        var pending = simEngine.GetPendingTasks()
                               .OrderBy(t => t.Duration)
                               .ToList();

        for (int i = 0; i < 10; i++)
        {
            if (i < pending.Count)
            {
                var t = pending[i];
                sensor.AddObservation(t.Duration);

                // FIX: Use the 'Type' property and convert it to a string for the switch.
                float typeVal;
                switch (t.Type.ToString().ToUpper())
                {
                    case "LOAD": typeVal = 0f; break;
                    case "UNLOAD": typeVal = 1f; break;
                    case "PROCESS": typeVal = 2f; break;
                    case "TRANSPORT": typeVal = 3f; break;
                    default: typeVal = 0f; break;
                }
                sensor.AddObservation(typeVal);
                sensor.AddObservation(GetNodeIdAsFloat(t.LocationNode.NodeId));
                sensor.AddObservation(simEngine.CurrentTime - t.CreationTime);
            }
            else
            {
                sensor.AddObservation(0f);
                sensor.AddObservation(0f);
                sensor.AddObservation(0f);
                sensor.AddObservation(0f);
            }
        }
        sensor.AddObservation((float)simEngine.GetTotalQueueLength());
    }

    public override void OnActionReceived(ActionBuffers actions)
    {
        if (!enableRL || !episodeActive || simEngine == null) return;

        while (simEngine.GetIdleWorkerCount() > 0 && simEngine.GetPendingTasks().Count > 0)
        {
            List<Task> sortedTasks = simEngine.GetPendingTasks()
                                              .OrderBy(t => t.Duration)
                                              .ToList();

            int chosenActionIndex = actions.DiscreteActions[0];

            if (chosenActionIndex < sortedTasks.Count)
            {
                Task taskToExecute = sortedTasks[chosenActionIndex];
                int maxQueueInSystem = sortedTasks.Max(t => t.LocationNode.CurrentQueueSize);
                int chosenTaskQueueLength = taskToExecute.LocationNode.CurrentQueueSize;

                if (chosenTaskQueueLength == maxQueueInSystem)
                {
                    AddReward(0.5f);
                }

                if (decisionLogger != null)
                {
                    var obsVector = new List<float>
                    {
                        (float)simEngine.GetIdleWorkerCount()
                    };
                    for (int i = 0; i < 10; i++)
                    {
                        if (i < sortedTasks.Count)
                        {
                            var t = sortedTasks[i];
                            obsVector.Add(t.Duration);
                            float typeVal;
                            // FIX: Use the 'Type' property and convert it to a string for the switch.
                            switch (t.Type.ToString().ToUpper())
                            {
                                case "LOAD": typeVal = 0f; break;
                                case "UNLOAD": typeVal = 1f; break;
                                case "PROCESS": typeVal = 2f; break;
                                case "TRANSPORT": typeVal = 3f; break;
                                default: typeVal = 0f; break;
                            }
                            obsVector.Add(typeVal);
                            obsVector.Add(GetNodeIdAsFloat(t.LocationNode.NodeId));
                            obsVector.Add(simEngine.CurrentTime - t.CreationTime);
                        }
                        else
                        {
                            obsVector.Add(0f); obsVector.Add(0f); obsVector.Add(0f); obsVector.Add(0f);
                        }
                    }
                    obsVector.Add((float)simEngine.GetTotalQueueLength());
                    decisionLogger.LogFullDecision(simEngine.CurrentTime, chosenActionIndex, sortedTasks, obsVector);
                }

                float actionReward = simEngine.ExecuteRLAction(taskToExecute);
                AddReward(actionReward);
            }
            else
            {
                AddReward(-0.05f);
                break;
            }
        }

        AddReward(-0.001f);

        int currentCompletedCount = simEngine.GetCompletedCount();
        if (currentCompletedCount > lastCompletedCount)
        {
            int newlyCompleted = currentCompletedCount - lastCompletedCount;
            AddReward(5.0f * newlyCompleted);
            lastCompletedCount = currentCompletedCount;
        }

        simEngine.ProcessEventBatch();

        if (simEngine.IsDone)
        {
            EndEpisodeWithReason("Batch completed");
            return;
        }

        if (simEngine.IsDeadlocked())
        {
            EndEpisodeWithReason("Simulation deadlocked");
        }
    }

    public override void Heuristic(in ActionBuffers actionsOut)
    {
        var discrete = actionsOut.DiscreteActions;
        discrete[0] = 0;
    }

    private void EndEpisodeWithReason(string reason)
    {
        if (!episodeActive) return;
        episodeActive = false;

        var results = simEngine.GetResults();
        Simulator.Instance.GenerateReportForRLEpisode(results);

        if (reason == "Simulation deadlocked")
        {
            AddReward(-1.0f);
        }

        Debug.Log($"=== RL EPISODE ENDED: {reason} ===");
        Debug.Log($"PERFORMANCE -- Throughput: {results.SystemThroughput:F4} | Avg Sojourn Time: {results.AverageSojournTime:F2}");
        EndEpisode();
    }

    private float GetNodeIdAsFloat(string nodeId)
    {
        switch (nodeId)
        {
            case "LC_Load": return 1f;
            case "LaserCutting_Machine": return 2f;
            case "LC_Unload": return 3f;
            case "Transport_LC": return 4f;
            case "PP_Load": return 5f;
            case "PowerPress_Machine": return 6f;
            case "PP_Unload": return 7f;
            case "Transport_PP_to_CNC": return 8f;
            case "CNC_Load": return 9f;
            case "CNCBending_Machine": return 10f;
            case "CNC_Unload": return 11f;
            default: return 0f;
        }
    }
}