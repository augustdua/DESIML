// BaseNode.cs (remove polling-related references if any, but your code doesn't have direct polling here)
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum MachineType
{
    Source,
    OneToOne,
    OneToMany,
    ManyToOne,
    Sink
}

public abstract class BaseNode
{
    public SimulationEngine simulator;
    protected NodeVisualizer _nodeVisualizer;
    // RL setup & state
    public float SetupTime { get; set; } = 0f;
    protected string LastProcessedTypeName { get; set; } = null;
    public MachineAgent RLAgent { get; set; }
    private string nextPartTypeFromRL = null;
    private bool isWaitingForRLDecision = false;

    // Core node properties
    public string NodeId { get; set; }
    public MachineType MachineType { get; set; } = MachineType.OneToOne;
    public int MaxQueueCapacity { get; set; } = 9999;
    public int ServerCapacity { get; set; } = 1;

    public List<string> RequiredPartTypes = new List<string>();
    public List<int> RequiredQuantities = new List<int>();
    public string OutputPartType = "FinalProduct";

    // Merging queue tracking
    protected Dictionary<string, List<Entity>> mergingQueues = new Dictionary<string, List<Entity>>();

    private Dictionary<string, NodeStatsByType> statsByType = new Dictionary<string, NodeStatsByType>();

    public enum QueueDiscipline
    {
        Priority,
        RoundRobin,
        FirstComeFirstServed,
        RL
    }
    public QueueDiscipline queueDiscipline = QueueDiscipline.Priority;

    // Data structures for multiple queues - changed to List for flexibility in RL removal
    protected Dictionary<string, List<Entity>> waitingQueues = new Dictionary<string, List<Entity>>();
    protected Dictionary<string, List<Entity>> entitiesWaitingForWorker = new Dictionary<string, List<Entity>>();
    protected List<Entity> entitiesBeingServed = new List<Entity>();

    // Variable to track the last queue serviced for Round Robin
    private int _lastRoundRobinIndex = -1;

    public virtual int CurrentQueueSize => waitingQueues.Values.Sum(q => q.Count);
    public int CurrentServerLoad => entitiesBeingServed.Count + entitiesWaitingForWorker.Values.Sum(list => list.Count);
    public bool IsQueueFull => CurrentQueueSize >= MaxQueueCapacity;
    public bool IsServerBusy => CurrentServerLoad >= ServerCapacity;

    // Statistics Fields
    private float cumulativeServiceTime = 0f;
    private float cumulativeTimeInQueue = 0f;
    private float cumulativeQueueLength = 0f;
    private int totalEntitiesQueued = 0;
    private float lastStateChangeTime = 0f;

    public virtual void Initialize(SimulationEngine sim)
    {
        this.simulator = sim;
        this._nodeVisualizer = sim.GetNodeVisualizer(this.NodeId);
        // === ADD THIS DEBUG LOG ===
        SimLogger.Log(0, $"[INIT] Node {NodeId}: ServerCapacity = {ServerCapacity}, MachineType = {MachineType}");
        entitiesBeingServed.Clear();
        waitingQueues.Clear();
        entitiesWaitingForWorker.Clear();
        statsByType.Clear();
        cumulativeServiceTime = 0f;
        cumulativeTimeInQueue = 0f;
        cumulativeQueueLength = 0f;
        totalEntitiesQueued = 0;
        lastStateChangeTime = 0f;
    }

    public virtual void Start() { }

    public virtual void HandleArrival(Entity entity, float currentTime)
    {
        entity.CurrentNodeId = this.NodeId;
        //if (IsQueueFull)
        //{
        //    Debug.LogWarning($"[Time: {currentTime:F2}] Node {NodeId} is full. Entity {entity.Id} (Type: {entity.TypeName}) will balk.");
        //    simulator.ScheduleEvent(new Event(currentTime + 1.0f, "ARRIVAL", entity, this.NodeId));
        //    return;
        //}

        UpdateQueueStatistics(currentTime); // Update stats before changing state
        EnsureQueuesExistForType(entity.TypeName);
        entity.TimeEnteredQueue = currentTime;
        waitingQueues[entity.TypeName].Add(entity);  // Add to end like Enqueue
        SimLogger.Log(currentTime, $"ENTITY ARRIVAL: Entity #{entity.Id} ({entity.TypeName}) at {NodeId}. (Queue Size: {CurrentQueueSize})");
        var stats = GetOrCreateStatsForType(entity.TypeName);
        stats.totalEntitiesQueued++;
        totalEntitiesQueued++; // Also increment the node-wide total

        TryStartProcessing(currentTime);
        UpdateAllEntityVisuals();
    }

    // In BaseNode.cs - TryStartProcessing method
    // In BaseNode.cs - Updated TryStartProcessing method
    public virtual bool TryStartProcessing(float time)
    {
        SimLogger.Log(time, $"[DEBUG] TryStartProcessing at {NodeId}: Queue size = {CurrentQueueSize}, Busy = {IsServerBusy}, Waiting for decision = {isWaitingForRLDecision}");

        if (IsServerBusy || CurrentQueueSize == 0) return false;

        // Safety check: If waiting but queue non-empty, reset flag to prevent permanent stall
        if (isWaitingForRLDecision && CurrentQueueSize > 0)
        {
            SimLogger.Log(time, "[WARN] WaitingForDecision true with non-empty queue - Potential stuck flag. Resetting to allow progress.");
            isWaitingForRLDecision = false;
        }

        if (isWaitingForRLDecision)
        {
            SimLogger.Log(time, "[DEBUG] Skipping TryStartProcessing - Still waiting for RL decision.");
            return false;
        }

        Entity entity = SelectNextEntityToProcess();
        if (entity == null)
        {
            SimLogger.Log(time, $"[DEBUG] No selectable entity at {NodeId}. Queue size: {CurrentQueueSize}");
            return false;
        }

        bool typeMatch = queueDiscipline != QueueDiscipline.RL || entity.TypeName == nextPartTypeFromRL;
        SimLogger.Log(time, $"[DEBUG] Selected Entity #{entity.Id} (Type: {entity.TypeName}, Chosen: {nextPartTypeFromRL ?? "None"}) - Match: {typeMatch}");

        if (!typeMatch)
        {
            SimLogger.Log(time, $"[DEBUG] Type mismatch - Re-adding Entity #{entity.Id} to queue at {NodeId}.");
            waitingQueues[entity.TypeName].Add(entity);
            return false;
        }

        waitingQueues[entity.TypeName].Remove(entity);
        if (queueDiscipline == QueueDiscipline.RL) nextPartTypeFromRL = null;

        // === ADD THIS DEBUG BEFORE REQUESTING WORKER ===
        DebugServerBusyStatus(entity, time, "BEFORE RequestWorker");

        RequestWorkerForEntity(entity, time, 0f);

        // === ADD THIS DEBUG AFTER REQUESTING WORKER ===
        DebugServerBusyStatus(entity, time, "AFTER RequestWorker");

        SimLogger.Log(time, $"[DEBUG] Processing started for Entity #{entity.Id} at {NodeId}");
        return true;
    }

    public void SetNextPartToProcess(string partTypeName)
    {
        nextPartTypeFromRL = partTypeName;
        isWaitingForRLDecision = false;
        simulator.ScheduleEvent(new Event(simulator.CurrentTime, "INTERNAL_PROCESS_CHECK", null, this.NodeId));
    }

    public virtual void OnWorkerAssigned(Entity entity, Worker worker, float currentTime)
    {
        // === ADD THIS DEBUG ===
        SimLogger.Log(currentTime, $"[ON_WORKER_ASSIGNED] {NodeId} - Entity #{entity.Id} assigned to Worker #{worker.Id}");
        SimLogger.Log(currentTime, $"[ON_WORKER_ASSIGNED] {NodeId} - entitiesBeingServed before: {entitiesBeingServed.Count}");

        EnsureQueuesExistForType(entity.TypeName);
        if (entitiesWaitingForWorker[entity.TypeName].Remove(entity))
        {
            entitiesBeingServed.Add(entity);
            entity.TimeEnteredService = currentTime;
            var stats = GetOrCreateStatsForType(entity.TypeName);
            float queueWaitTime = currentTime - entity.TimeEnteredQueue;
            stats.queueWaitTimes.Add(queueWaitTime);
            stats.cumulativeTimeInQueue += queueWaitTime;
            UpdateTypeQueueStatistics(entity.TypeName, currentTime);
            UpdateAllEntityVisuals();
        }

        // === ADD THIS DEBUG ===
        SimLogger.Log(currentTime, $"[ON_WORKER_ASSIGNED] {NodeId} - entitiesBeingServed after: {entitiesBeingServed.Count}");
        SimLogger.Log(currentTime, $"[ON_WORKER_ASSIGNED] {NodeId} - List contents: [{string.Join(", ", entitiesBeingServed.Select(e => $"#{e.Id}"))}]");
    }

    protected virtual void HandleDeparture(Entity entity, float currentTime)
    {
        // --- ADD THESE DEBUG LOGS ---
        SimLogger.Log(currentTime, $"[HANDLE_DEPARTURE] {NodeId} - Entity #{entity.Id} departing");
        SimLogger.Log(currentTime, $"[HANDLE_DEPARTURE] {NodeId} - entitiesBeingServed before removal: {entitiesBeingServed.Count}");
        SimLogger.Log(currentTime, $"[HANDLE_DEPARTURE] {NodeId} - List contents before: [{string.Join(", ", entitiesBeingServed.Select(e => $"#{e.Id}"))}]");

        SimLogger.Log(currentTime, $"[ROUTING] HandleDeparture called for Entity #{entity.Id} at Node {this.NodeId}.");

        entitiesBeingServed.Remove(entity);

        // --- ADD THESE DEBUG LOGS ---
        SimLogger.Log(currentTime, $"[HANDLE_DEPARTURE] {NodeId} - entitiesBeingServed after removal: {entitiesBeingServed.Count}");
        SimLogger.Log(currentTime, $"[HANDLE_DEPARTURE] {NodeId} - List contents after: [{string.Join(", ", entitiesBeingServed.Select(e => $"#{e.Id}"))}]");

        this.LastProcessedTypeName = entity.TypeName;
        switch (this.MachineType)
        {
            case MachineType.OneToOne:
                HandleOneToOneOperation(entity, currentTime);
                break;
            case MachineType.OneToMany:
                HandleSplittingOperation(entity, currentTime);
                break;
            case MachineType.ManyToOne:
                HandleMergingOperation(entity, currentTime);
                break;
            case MachineType.Source:
            case MachineType.Sink:
                HandleOneToOneOperation(entity, currentTime);
                break;
        }
        TryStartProcessing(currentTime);
        UpdateAllEntityVisuals();
    }

    // In BaseNode.cs

    private void HandleOneToOneOperation(Entity entity, float currentTime)
    {
        List<string> processPlan = entity.Type.ProcessPlan;

        // FIX: Increment the step index first to get the *next* destination.
        entity.ProcessStepIndex++;

        // --- ADD THESE LOGS ---
        SimLogger.Log(currentTime, $"[ROUTING] Entity #{entity.Id} entering HandleOneToOneOperation. Current Step Index: {entity.ProcessStepIndex}. Plan: [{string.Join(", ", processPlan)}]");

        // Now, the index points to the correct next step in the plan.
        if (processPlan != null && entity.ProcessStepIndex < processPlan.Count)
        {
            string nextNodeId = processPlan[entity.ProcessStepIndex];
            // --- ADD THIS LOG ---
            SimLogger.Log(currentTime, $"[ROUTING] Based on index {entity.ProcessStepIndex}, next destination is '{nextNodeId}'. Scheduling arrival.");
            simulator.ScheduleEvent(new Event(currentTime, "ARRIVAL", entity, nextNodeId));
            UpdateVisualsForNextNode(entity, nextNodeId);
            // The index is now correct for when the entity arrives at the next node.
        }
        else
        {
            // The entity has completed its process plan. Send it to the Sink.
            var sinkEvent = new Event(currentTime, "ARRIVAL", entity, "Sink");
            simulator.ScheduleEvent(sinkEvent);
            UpdateVisualsForNextNode(entity, "Sink");
        }
    }

    protected void HandleSplittingOperation(Entity entity, float currentTime)
    {
        if (entity.Type.ChildPartTypes == null || entity.Type.ChildPartTypes.Count == 0)
        {
            HandleOneToOneOperation(entity, currentTime);
            return;
        }

        if (entity.Type.ChildQuantities == null || entity.Type.ChildQuantities.Count != entity.Type.ChildPartTypes.Count)
        {
            Debug.LogError($"Entity {entity.TypeName} has mismatched child types and quantities!");
            HandleOneToOneOperation(entity, currentTime);
            return;
        }

        simulator.DestroyEntityVisual(entity.Id);

        var allTypes = simulator.GetAvailableEntityTypes();
        int totalTypes = allTypes.Count > 0 ? allTypes.Count : 1;

        for (int i = 0; i < entity.Type.ChildPartTypes.Count; i++)
        {
            string childTypeName = entity.Type.ChildPartTypes[i];
            int quantity = entity.Type.ChildQuantities[i];

            var childEntityType = simulator.GetAvailableEntityTypes().FirstOrDefault(t => t.Name == childTypeName);

            if (childEntityType == null)
            {
                Debug.LogError($"Child part type '{childTypeName}' not found!");
                continue;
            }

            for (int j = 0; j < quantity; j++)
            {
                var childEntity = new Entity(childEntityType)
                {
                    CreationTime = currentTime,
                    OrderId = entity.OrderId,
                    ProcessStepIndex = 0
                };

                childEntity.ParentEntityIds.Add(entity.Id);

                simulator.InstantiateEntityVisual(childEntity);

                if (simulator.config.EnableVisualsAndLogs && _nodeVisualizer != null)
                {
                    int typeIndex = Mathf.Max(0, allTypes.FindIndex(t => t.Name == childEntity.Type.Name));
                    Vector3 splittingNodePos = _nodeVisualizer.GetPositionForEntity(childEntity, j, typeIndex, totalTypes);
                    simulator.UpdateEntityVisualTarget(childEntity.Id, splittingNodePos, childEntity.Type.VisualColor);
                }

                if (childEntityType.ProcessPlan != null && childEntityType.ProcessPlan.Count > 0)
                {
                    string firstNodeId = childEntityType.ProcessPlan[0];
                    simulator.ScheduleEvent(new Event(currentTime, "ARRIVAL", childEntity, firstNodeId));
                }
                else
                {
                    Debug.LogWarning($"Child entity {childTypeName} has no process plan!");
                }
            }
        }
    }

    protected void HandleMergingOperation(Entity entity, float currentTime)
    {
        HandleOneToOneOperation(entity, currentTime);
    }

    protected abstract void RequestWorkerForEntity(Entity entity, float currentTime, float setupDuration);

    private void UpdateVisualsForNextNode(Entity entity, string nextNodeId)
    {
        if (simulator.config.EnableVisualsAndLogs && simulator.TryGetNodeVisualizer(nextNodeId, out var nextViz))
        {
            var allTypes = simulator.GetAvailableEntityTypes();
            int typeIdx = allTypes.FindIndex(t => t.Name == entity.Type.Name);
            Vector3 nextPos = nextViz.GetPositionForEntity(entity, 0, Mathf.Max(0, typeIdx), allTypes.Count);
            simulator.UpdateEntityVisualTarget(entity.Id, nextPos, entity.Type.VisualColor);
        }
    }

    public void AddToCumulativeServiceTime(float serviceDuration, string entityType)
    {
        var stats = GetOrCreateStatsForType(entityType);
        stats.cumulativeServiceTime += serviceDuration;
        stats.totalEntitiesServed++;
        stats.serviceTimes.Add(serviceDuration);

        this.cumulativeServiceTime += serviceDuration;
    }

    public virtual NodeStats GetFinalStats(float simMaxTime)
    {
        float utilization = (simMaxTime > 0) ? cumulativeServiceTime / (simMaxTime * ServerCapacity) : 0;
        UpdateQueueStatistics(simMaxTime);
        float avgQueueLength = (simMaxTime > 0) ? cumulativeQueueLength / simMaxTime : 0;
        float avgTimeInQueue = (totalEntitiesQueued == 0) ? 0 : cumulativeTimeInQueue / totalEntitiesQueued;

        return new NodeStats
        {
            Utilization = utilization,
            AvgQueueLength = avgQueueLength,
            AvgTimeInQueue = avgTimeInQueue
        };
    }

    public virtual void UpdateVisuals()
    {
        if (_nodeVisualizer != null)
        {
            _nodeVisualizer.UpdateUIDisplay(CurrentQueueSize, CurrentServerLoad, ServerCapacity);
        }
    }

    public virtual void UpdateAllEntityVisuals()
    {
        if (!simulator.config.EnableVisualsAndLogs) return;

        if (_nodeVisualizer == null)
        {
            Debug.LogError($"Node '{NodeId}': Visuals FAILED because the '_nodeVisualizer' reference is NULL.");
            return;
        }

        var allTypes = simulator.GetAvailableEntityTypes();
        int totalTypes = allTypes.Count > 0 ? allTypes.Count : 1;

        foreach (var entity in entitiesBeingServed)
        {
            int typeIndex = Mathf.Max(0, allTypes.FindIndex(t => t.Name == entity.Type.Name));
            Vector3 pos = _nodeVisualizer.GetPositionForEntity(entity, -1, typeIndex, totalTypes);
            simulator.UpdateEntityVisualTarget(entity.Id, pos, entity.Type.VisualColor);
        }

        var allWaitingEntitiesByType = new Dictionary<string, List<Entity>>();
        foreach (var kvp in waitingQueues)
        {
            if (!allWaitingEntitiesByType.ContainsKey(kvp.Key)) allWaitingEntitiesByType[kvp.Key] = new List<Entity>();
            allWaitingEntitiesByType[kvp.Key].AddRange(kvp.Value);
        }
        foreach (var kvp in entitiesWaitingForWorker)
        {
            if (!allWaitingEntitiesByType.ContainsKey(kvp.Key)) allWaitingEntitiesByType[kvp.Key] = new List<Entity>();
            allWaitingEntitiesByType[kvp.Key].AddRange(kvp.Value);
        }

        foreach (var kvp in allWaitingEntitiesByType)
        {
            string typeName = kvp.Key;
            var combinedQueue = kvp.Value;
            int typeIndex = Mathf.Max(0, allTypes.FindIndex(t => t.Name == typeName));
            int positionInQueue = 0;
            foreach (var entity in combinedQueue)
            {
                Vector3 pos = _nodeVisualizer.GetPositionForEntity(entity, positionInQueue, typeIndex, totalTypes);
                simulator.UpdateEntityVisualTarget(entity.Id, pos, entity.Type.VisualColor);
                positionInQueue++;
            }
        }

        UpdateVisuals();
    }

    protected virtual bool CanStartMerging()
    {
        if (MachineType != MachineType.ManyToOne) return false;

        for (int i = 0; i < RequiredPartTypes.Count; i++)
        {
            string partType = RequiredPartTypes[i];
            int requiredQty = RequiredQuantities[i];

            if (!mergingQueues.ContainsKey(partType) ||
                mergingQueues[partType].Count < requiredQty)
            {
                return false;
            }
        }
        return true;
    }

    protected virtual Entity CreateMergedEntity(float currentTime)
    {
        List<Entity> consumedEntities = new List<Entity>();

        for (int i = 0; i < RequiredPartTypes.Count; i++)
        {
            string partType = RequiredPartTypes[i];
            int requiredQty = RequiredQuantities[i];

            for (int j = 0; j < requiredQty; j++)
            {
                if (mergingQueues[partType].Count > 0)
                {
                    Entity consumed = mergingQueues[partType][0];
                    mergingQueues[partType].RemoveAt(0);
                    consumedEntities.Add(consumed);
                }
            }
        }

        var outputEntityType = simulator.GetAvailableEntityTypes()
            .FirstOrDefault(t => t.Name == OutputPartType);

        if (outputEntityType == null)
        {
            Debug.LogError($"Output part type '{OutputPartType}' not found!");
            return null;
        }

        var mergedEntity = new Entity(outputEntityType)
        {
            CreationTime = currentTime,
            ProcessStepIndex = 0
        };

        if (simulator.config.EnableVisualsAndLogs)
        {
            string inputParts = string.Join(", ", consumedEntities.Select(e => $"{e.TypeName}#{e.Id}"));
            Debug.Log($"[{NodeId}] MERGING: {inputParts} → {mergedEntity.TypeName}#{mergedEntity.Id}");
        }

        foreach (var consumed in consumedEntities)
        {
            simulator.DestroyEntityVisual(consumed.Id);
        }

        return mergedEntity;
    }

    protected virtual void HandleMergingArrival(Entity entity, float currentTime)
    {
        if (!mergingQueues.ContainsKey(entity.TypeName))
        {
            mergingQueues[entity.TypeName] = new List<Entity>();
        }

        mergingQueues[entity.TypeName].Add(entity);

        if (simulator.config.EnableVisualsAndLogs)
        {
            Debug.Log($"[{NodeId}] Entity {entity.Id} ({entity.TypeName}) added to merging queue. " +
                      $"Queue status: {string.Join(", ", mergingQueues.Select(kvp => $"{kvp.Key}:{kvp.Value.Count}"))}");
        }
    }

    public virtual DetailedNodeStats GetDetailedFinalStats(float simMaxTime)
    {
        var detailedStats = new DetailedNodeStats
        {
            NodeId = this.NodeId,
            TotalSimulationTime = simMaxTime,
            StatsByType = new Dictionary<string, NodeStatsByType>()
        };

        float utilization = (simMaxTime > 0) ? cumulativeServiceTime / (simMaxTime * ServerCapacity) : 0;
        UpdateQueueStatistics(simMaxTime);
        float avgQueueLength = (simMaxTime > 0) ? cumulativeQueueLength / simMaxTime : 0;
        float avgTimeInQueue = (totalEntitiesQueued == 0) ? 0 : cumulativeTimeInQueue / totalEntitiesQueued;

        detailedStats.OverallStats = new NodeStats
        {
            Utilization = utilization,
            AvgQueueLength = avgQueueLength,
            AvgTimeInQueue = avgTimeInQueue
        };

        foreach (var kvp in statsByType)
        {
            var typeStats = kvp.Value;
            UpdateTypeQueueStatistics(kvp.Key, simMaxTime);

            detailedStats.StatsByType[kvp.Key] = new NodeStatsByType
            {
                totalEntitiesQueued = typeStats.totalEntitiesQueued,
                totalEntitiesServed = typeStats.totalEntitiesServed,
                cumulativeServiceTime = typeStats.cumulativeServiceTime,
                cumulativeTimeInQueue = typeStats.cumulativeTimeInQueue,
                cumulativeQueueLength = typeStats.cumulativeQueueLength,
                serviceTimes = new List<float>(typeStats.serviceTimes),
                queueWaitTimes = new List<float>(typeStats.queueWaitTimes)
            };
        }

        return detailedStats;
    }

    private void UpdateQueueStatistics(float currentTime)
    {
        float timeDelta = currentTime - lastStateChangeTime;
        if (timeDelta > 0)
        {
            cumulativeQueueLength += CurrentQueueSize * timeDelta;
        }
        lastStateChangeTime = currentTime;
    }

    public void EnsureQueuesExistForType(string typeName)
    {
        if (!waitingQueues.ContainsKey(typeName))
        {
            waitingQueues[typeName] = new List<Entity>();
            entitiesWaitingForWorker[typeName] = new List<Entity>();
        }
    }

    private NodeStatsByType GetOrCreateStatsForType(string typeName)
    {
        if (!statsByType.ContainsKey(typeName))
        {
            statsByType[typeName] = new NodeStatsByType();
        }
        return statsByType[typeName];
    }

    private bool HasWaitingEntities() => waitingQueues.Values.Any(q => q.Count > 0);

    protected virtual Entity SelectNextEntityToProcess()
    {
        switch (queueDiscipline)
        {
            case QueueDiscipline.Priority:
                return SelectByPriority();
            case QueueDiscipline.RoundRobin:
                return SelectByRoundRobin();
            case QueueDiscipline.FirstComeFirstServed:
                return SelectByFCFS();
            case QueueDiscipline.RL:
                return SelectByRL();
            default:
                return SelectByFCFS();
        }
    }

    private Entity SelectByRL()
    {
        if (IsServerBusy || !HasWaitingEntities())
        {
            return null;
        }

        if (RLAgent == null)
        {
            Debug.LogError($"[{NodeId}] Queue discipline is set to RL, but no RLAgent has been assigned!");
            return SelectByFCFS();
        }

        if (isWaitingForRLDecision)
        {
            return null;
        }

        if (!string.IsNullOrEmpty(nextPartTypeFromRL))
        {
            if (waitingQueues.TryGetValue(nextPartTypeFromRL, out var q) && q.Count > 0)
            {
                var entityToProcess = q[0];  // Select front without dequeue yet
                // Do not dequeue or clear here - done in TryStartProcessing if success
                return entityToProcess;
            }
            else
            {
                Debug.LogWarning($"[BaseNode:{NodeId}] Agent chose to process '{nextPartTypeFromRL}', but this part type is not available in the queue. Ignoring and waiting for the next poll.");
                nextPartTypeFromRL = null;
                return null;
            }
        }

        Debug.Log($"[BaseNode:{NodeId}] Is idle and has items in queue. Requesting a new decision from the RL agent.");
        isWaitingForRLDecision = true;
        RLAgent.RequestDecisionFromAgent();
        return null;
    }

    private Entity SelectByPriority()
    {
        Entity bestEntity = null;
        string bestQueueKey = null;

        foreach (var kvp in waitingQueues)
        {
            if (kvp.Value.Count > 0)
            {
                Entity currentEntity = kvp.Value[0];
                if (bestEntity == null || currentEntity.GetPriority() < bestEntity.GetPriority())
                {
                    bestEntity = currentEntity;
                    bestQueueKey = kvp.Key;
                }
            }
        }
        if (bestEntity != null)
        {
            waitingQueues[bestQueueKey].RemoveAt(0);
            return bestEntity;
        }
        return null;
    }

    private Entity SelectByRoundRobin()
    {
        var availableQueueKeys = waitingQueues
            .Where(q => q.Value.Count > 0)
            .Select(q => q.Key)
            .OrderBy(key => key)
            .ToList();

        if (availableQueueKeys.Count == 0)
        {
            return null;
        }

        _lastRoundRobinIndex++;

        for (int i = 0; i < availableQueueKeys.Count; i++)
        {
            int currentIndex = (_lastRoundRobinIndex + i) % availableQueueKeys.Count;

            string selectedQueueKey = availableQueueKeys[currentIndex];

            if (waitingQueues[selectedQueueKey].Count > 0)
            {
                _lastRoundRobinIndex = currentIndex;
                var entity = waitingQueues[selectedQueueKey][0];
                waitingQueues[selectedQueueKey].RemoveAt(0);
                return entity;
            }
        }

        return null;
    }

    private Entity SelectByFCFS()
    {
        Entity earliestEntity = null;
        string earliestQueue = null;
        float earliestTime = float.MaxValue;
        foreach (var kvp in waitingQueues)
        {
            if (kvp.Value.Count > 0)
            {
                var entity = kvp.Value[0];
                if (entity.TimeEnteredQueue < earliestTime)
                {
                    earliestTime = entity.TimeEnteredQueue;
                    earliestEntity = entity;
                    earliestQueue = kvp.Key;
                }
            }
        }
        if (earliestEntity != null && earliestQueue != null)
        {
            waitingQueues[earliestQueue].RemoveAt(0);
        }
        return earliestEntity;
    }

    public virtual string GetStatistics() => $"{NodeId}: Q={CurrentQueueSize}, Srv={CurrentServerLoad}/{ServerCapacity}";

    public int GetQueueCount() => CurrentQueueSize;
    public int GetNumInService() => entitiesBeingServed.Count;
    public List<Entity> GetInServiceEntities() => new List<Entity>(entitiesBeingServed);
    public List<Entity> GetQueueContents() => waitingQueues.Values.SelectMany(q => q).ToList();

    private void UpdateTypeQueueStatistics(string typeName, float currentTime)
    {
        if (!statsByType.ContainsKey(typeName)) return;

        var typeStats = statsByType[typeName];
        float timeDelta = currentTime - typeStats.lastStateChangeTime;

        if (timeDelta > 0)
        {
            int typeQueueSize = 0;
            if (waitingQueues.ContainsKey(typeName))
                typeQueueSize += waitingQueues[typeName].Count;
            if (entitiesWaitingForWorker.ContainsKey(typeName))
                typeQueueSize += entitiesWaitingForWorker[typeName].Count;

            typeStats.cumulativeQueueLength += typeQueueSize * timeDelta;
        }

        typeStats.lastStateChangeTime = currentTime;
    }

    public virtual void Reset()
    {
        this.Initialize(this.simulator);
        this.LastProcessedTypeName = null;
        this.nextPartTypeFromRL = null;
        this.isWaitingForRLDecision = false;
    }

    protected void DebugServerBusyStatus(Entity entity, float currentTime, string phase)
    {
        SimLogger.Log(currentTime, $"[SERVER_BUG] {NodeId} - {phase}");
        SimLogger.Log(currentTime, $"[SERVER_BUG] {NodeId} - Entity #{entity.Id} - IsServerBusy: {IsServerBusy}");
        SimLogger.Log(currentTime, $"[SERVER_BUG] {NodeId} - entitiesBeingServed: {entitiesBeingServed.Count}");
        SimLogger.Log(currentTime, $"[SERVER_BUG] {NodeId} - entitiesWaitingForWorker: {entitiesWaitingForWorker.Values.Sum(list => list.Count)}");
        SimLogger.Log(currentTime, $"[SERVER_BUG] {NodeId} - CurrentServerLoad: {CurrentServerLoad}, ServerCapacity: {ServerCapacity}");
    }
}