//// In Scripts/DecisionNode.cs
//using System;
//using System.Collections.Generic;
//using System.Linq; // For Sum()
//using UnityEngine;

//public class DecisionNode : BaseNode
//{
//    private object routingMapConfig;
//    public Dictionary<string, float> Stats { get; private set; }

//    /// <summary>
//    /// FIX: The constructor no longer tries to call a non-existent base constructor.
//    /// Instead, it sets the base class properties (NodeId, simulator) directly.
//    /// </summary>
//    public DecisionNode(string nodeId, object routingMap, SimulationEngine sim)
//    {
//        // Set properties of the BASE class
//        this.NodeId = nodeId;
//        this.simulator = sim;

//        // Set properties of THIS class
//        this.routingMapConfig = routingMap;
//        this.Stats = new Dictionary<string, float> { { "arrivals", 0f }, { "last_event_time", 0f } };

//        // Validation logic
//        if (routingMapConfig is Dictionary<string, float> simpleMap)
//        {
//            if (Math.Abs(simpleMap.Values.Sum() - 1.0f) > 0.001f)
//                Debug.LogError($"Probabilities do not sum to 1 for DecisionNode {nodeId}");
//        }
//        else if (routingMapConfig is Dictionary<string, Dictionary<string, float>> classMap)
//        {
//            foreach (var kvp in classMap)
//            {
//                if (Math.Abs(kvp.Value.Values.Sum() - 1.0f) > 0.001f)
//                    Debug.LogError($"Probabilities do not sum to 1 for DecisionNode {nodeId}, class {kvp.Key}");
//            }
//        }
//        else
//        {
//            Debug.LogError($"Invalid routing_map type for DecisionNode {nodeId}");
//        }
//    }
//    protected override void RequestWorkerForEntity(Entity entity, float currentTime)
//    {
//        // This node type does not use workers or processing tasks.
//        // This method is implemented only to satisfy the abstract base class requirements.
//    }

//    /// <summary>
//    /// FIX: Added the missing abstract method implementation required by BaseNode.
//    /// Decision nodes are instantaneous, so this method is empty.
//    /// </summary>
//    //protected override void StartProcessing(Entity entity, float currentTime)
//    //{
//    //    // Decision nodes are instantaneous and do not "process" entities in the traditional sense.
//    //    // This method is implemented to satisfy the abstract base class requirement.
//    //}

//    // Decision nodes are typically instantaneous, no time-weighted stats like Lq needed.
//    // Removed override since the base method signature doesn't match
//    private void UpdateStatsTimeAverages(float currentTime)
//    {
//        Stats["last_event_time"] = currentTime;
//    }

//    public override void HandleArrival(Entity entity, float currentTime)
//    {
//        UpdateStatsTimeAverages(currentTime);
//        Stats["arrivals"]++;

//        Dictionary<string, float> actualMap = null;

//        // Using JobClass property from Entity
//        if (routingMapConfig is Dictionary<string, Dictionary<string, float>> classSpecificMap)
//        {
//            if (classSpecificMap.TryGetValue(entity.JobClass, out var jobClassMap))
//            {
//                actualMap = jobClassMap;
//            }
//            else if (classSpecificMap.TryGetValue("default", out var defaultMap))
//            {
//                actualMap = defaultMap;
//            }
//        }
//        else if (routingMapConfig is Dictionary<string, float> simpleMap)
//        {
//            actualMap = simpleMap;
//        }

//        if (actualMap == null || actualMap.Count == 0)
//        {
//            Debug.LogError($"Cannot determine routing map or map is empty for E{entity.Id}({entity.JobClass}) at DNode {NodeId}");
//            return;
//        }

//        List<string> destinations = actualMap.Keys.ToList();
//        List<float> probabilities = actualMap.Values.ToList();

//        float randomChoice = UnityEngine.Random.value;
//        float cumulativeProb = 0f;
//        string chosenDestId = destinations.Last(); // Fallback

//        for (int i = 0; i < destinations.Count; i++)
//        {
//            cumulativeProb += probabilities[i];
//            if (randomChoice <= cumulativeProb)
//            {
//                chosenDestId = destinations[i];
//                break;
//            }
//        }

//        simulator.LogAnimationEvent($"ENTITY_ROUTED_E{entity.Id}({entity.JobClass})", entity.Id, NodeId, chosenDestId);
//        simulator.ScheduleEvent(new Event(currentTime, "ARRIVAL", entity, chosenDestId));
//    }
//}