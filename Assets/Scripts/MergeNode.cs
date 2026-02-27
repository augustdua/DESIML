using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class MergeNode : BaseNode
{
    public Func<float> ProcessingTimeSampler { get; set; } = () => 1.0f;
    private MergeNodeStats mergeStats = new MergeNodeStats();
    private Dictionary<int, float> componentArrivalTimes = new Dictionary<int, float>();

    public override void Initialize(SimulationEngine sim)
    {
        this.MachineType = MachineType.ManyToOne;
        base.Initialize(sim);
        SimLogger.Log(0f, $"NODE {NodeId}: MergeNode initialized with required parts: [{string.Join(", ", RequiredPartTypes)}]");
        SimLogger.Log(0f, $"NODE {NodeId}: Required quantities: [{string.Join(", ", RequiredQuantities)}]");
        SimLogger.Log(0f, $"NODE {NodeId}: Output part type: {OutputPartType}");
        InitializeMergeStats();
    }

    #region Stats Handling
    public List<string> GetMissingComponentTypes()
    {
        var missing = new List<string>();
        for (int i = 0; i < RequiredPartTypes.Count; i++)
        {
            string partType = RequiredPartTypes[i];
            int requiredQty = RequiredQuantities[i];
            int currentQty = mergingQueues.ContainsKey(partType) ? mergingQueues[partType].Count : 0;
            if (currentQty < requiredQty)
            {
                missing.Add(partType);
            }
        }
        return missing;
    }

    private void InitializeMergeStats()
    {
        mergeStats.NodeId = this.NodeId;
        foreach (var componentType in RequiredPartTypes)
        {
            mergeStats.ComponentStats[componentType] = new ComponentFlowStats { ComponentType = componentType };
        }
    }

    private void TrackComponentArrival(Entity entity, float currentTime)
    {
        componentArrivalTimes[entity.Id] = currentTime;
        if (mergeStats.ComponentStats.ContainsKey(entity.TypeName))
        {
            var componentStats = mergeStats.ComponentStats[entity.TypeName];
            componentStats.ArrivalTimes.Add(currentTime);
            componentStats.ComponentsInSystem++;
        }
    }

    private void TrackComponentConsumption(Entity entity, float currentTime)
    {
        if (componentArrivalTimes.TryGetValue(entity.Id, out float arrivalTime))
        {
            float flowTime = currentTime - arrivalTime;
            if (mergeStats.ComponentStats.ContainsKey(entity.TypeName))
            {
                var componentStats = mergeStats.ComponentStats[entity.TypeName];
                componentStats.FlowTimes.Add(flowTime);
                componentStats.ConsumptionTimes.Add(currentTime);
                componentStats.ComponentsConsumed++;
                componentStats.ComponentsInSystem--;
            }
            componentArrivalTimes.Remove(entity.Id);
        }
    }

    private void TrackBOMAssembly(float currentTime, float processingDuration)
    {
        mergeStats.BOMStats.CompleteBOMsCreated++;
        mergeStats.BOMStats.BOMCreationTimes.Add(currentTime);
        mergeStats.BOMStats.TotalBOMProcessingTime += processingDuration;
    }

    public MergeNodeStats GetMergeNodeStats(float totalSimulationTime)
    {
        mergeStats.TotalSimulationTime = totalSimulationTime;
        return mergeStats;
    }
    #endregion

    #region Debug Logging Methods
    private void LogCurrentQueueStates(float currentTime, string triggerEvent)
    {
        SimLogger.Log(currentTime, $"NODE {NodeId}: ═══ QUEUE STATE DEBUG - {triggerEvent} ═══");

        // Log staging queues (mergingQueues) - components waiting for complete BOM
        SimLogger.Log(currentTime, $"NODE {NodeId}: STAGING QUEUES (components waiting for complete BOM):");
        foreach (var partType in RequiredPartTypes)
        {
            int requiredQty = RequiredQuantities[RequiredPartTypes.IndexOf(partType)];
            int currentQty = mergingQueues.ContainsKey(partType) ? mergingQueues[partType].Count : 0;
            string status = currentQty >= requiredQty ? "READY" : "WAITING";

            SimLogger.Log(currentTime, $"NODE {NodeId}: - {partType}: {currentQty}/{requiredQty} [{status}]");

            if (mergingQueues.ContainsKey(partType) && mergingQueues[partType].Count > 0)
            {
                string entityIds = string.Join(", ", mergingQueues[partType].Select(e => $"#{e.Id}"));
                SimLogger.Log(currentTime, $"NODE {NodeId}: - {partType} entities: {entityIds}");
            }
        }

        // Log overflow queues (waitingQueues) - excess entities beyond BOM requirements
        SimLogger.Log(currentTime, $"NODE {NodeId}: OVERFLOW QUEUES (excess entities beyond BOM):");
        if (waitingQueues != null)
        {
            foreach (var kvp in waitingQueues)
            {
                string queueType = kvp.Key;
                var queueEntities = kvp.Value;
                if (queueEntities.Count > 0)
                {
                    string entityIds = string.Join(", ", queueEntities.Select(e => $"#{e.Id}"));
                    SimLogger.Log(currentTime, $"NODE {NodeId}: - {queueType} overflow: {queueEntities.Count} entities [{entityIds}]");
                }
                else
                {
                    SimLogger.Log(currentTime, $"NODE {NodeId}: - {queueType} overflow: EMPTY");
                }
            }
        }

        // Log entities waiting for worker
        SimLogger.Log(currentTime, $"NODE {NodeId}: ENTITIES WAITING FOR WORKER:");
        if (entitiesWaitingForWorker != null)
        {
            foreach (var kvp in entitiesWaitingForWorker)
            {
                string entityType = kvp.Key;
                var waitingEntities = kvp.Value;
                if (waitingEntities.Count > 0)
                {
                    string entityIds = string.Join(", ", waitingEntities.Select(e => $"#{e.Id}"));
                    SimLogger.Log(currentTime, $"NODE {NodeId}: - {entityType} waiting for worker: {waitingEntities.Count} entities [{entityIds}]");
                }
            }
        }

        // Log server status
        SimLogger.Log(currentTime, $"NODE {NodeId}: SERVER STATUS: {(IsServerBusy ? "BUSY" : "IDLE")}");

        // Log BOM completion status
        bool canMerge = CanStartMerging();
        SimLogger.Log(currentTime, $"NODE {NodeId}: BOM COMPLETE: {(canMerge ? "YES - CAN START MERGE" : "NO - MISSING COMPONENTS")}");

        if (!canMerge)
        {
            var missingTypes = GetMissingComponentTypes();
            SimLogger.Log(currentTime, $"NODE {NodeId}: MISSING COMPONENT TYPES: [{string.Join(", ", missingTypes)}]");
        }

        SimLogger.Log(currentTime, $"NODE {NodeId}: ═══ END QUEUE STATE DEBUG ═══");
    }
    #endregion

    public override void HandleArrival(Entity entity, float currentTime)
    {
        entity.CurrentNodeId = this.NodeId;

        if (RequiredPartTypes.Contains(entity.TypeName))
        {
            HandleComponentArrival(entity, currentTime);
            // Add comprehensive logging after each component arrival
            LogCurrentQueueStates(currentTime, $"COMPONENT ARRIVAL - {entity.TypeName} #{entity.Id}");
        }
        else
        {
            // Handle non-component entities (shouldn't happen in a proper merge node, but just in case)
            base.HandleArrival(entity, currentTime);
            LogCurrentQueueStates(currentTime, $"NON-COMPONENT ARRIVAL - {entity.TypeName} #{entity.Id}");
        }
    }

    private void HandleComponentArrival(Entity entity, float currentTime)
    {
        SimLogger.Log(currentTime, $"NODE {NodeId}: COMPONENT '{entity.TypeName}' #{entity.Id} arrived");
        TrackComponentArrival(entity, currentTime);
        StageOrOverflow(entity, currentTime);
        TryAssemble(currentTime);
        UpdateAllEntityVisuals();
    }

    private void StageOrOverflow(Entity entity, float currentTime)
    {
        // Initialize mergingQueues for this type if it doesn't exist
        if (!mergingQueues.ContainsKey(entity.TypeName))
        {
            mergingQueues[entity.TypeName] = new List<Entity>();
        }

        // Check if we need this component type for the BOM
        int partIndex = RequiredPartTypes.IndexOf(entity.TypeName);
        if (partIndex >= 0)
        {
            int requiredQty = RequiredQuantities[partIndex];
            int currentQty = mergingQueues[entity.TypeName].Count;

            if (currentQty < requiredQty)
            {
                // We need this component - add to staging area
                mergingQueues[entity.TypeName].Add(entity);
                SimLogger.Log(currentTime, $"NODE {NodeId}: Component '{entity.TypeName}' #{entity.Id} STAGED (needed for BOM)");
                return;
            }
        }

        // If we reach here, this is an overflow entity - add to waiting queue
        EnsureQueuesExistForType(entity.TypeName);
        waitingQueues[entity.TypeName].Add(entity);
        SimLogger.Log(currentTime, $"NODE {NodeId}: Component '{entity.TypeName}' #{entity.Id} sent to OVERFLOW (BOM already satisfied)");
    }

    protected override bool CanStartMerging()
    {
        for (int i = 0; i < RequiredPartTypes.Count; i++)
        {
            string part = RequiredPartTypes[i];
            int req = RequiredQuantities[i];
            int avail = mergingQueues.ContainsKey(part) ? mergingQueues[part].Count : 0;
            if (avail < req)
            {
                return false;
            }
        }
        return true;
    }

    private void TryAssemble(float currentTime)
    {
        if (IsServerBusy || !CanStartMerging())
        {
            SimLogger.Log(currentTime, $"NODE {NodeId}: TryAssemble BLOCKED - ServerBusy: {IsServerBusy}, CanStartMerging: {CanStartMerging()}");
            return;
        }

        SimLogger.Log(currentTime, $"NODE {NodeId}: 🔥 START MERGE 🔥");

        Entity mergedEntity = CreateMergedEntity(currentTime);
        if (mergedEntity == null)
        {
            SimLogger.Log(currentTime, $"NODE {NodeId}: ERROR - CreateMergedEntity returned NULL!");
            return;
        }

        List<Entity> consumed = ConsumeRequiredEntities();
        foreach (var c in consumed)
        {
            TrackComponentConsumption(c, currentTime);
            simulator.DestroyEntityVisual(c.Id);
        }

        RequestWorkerForEntity(mergedEntity, currentTime, 0f);

        // After consuming components, try to move overflow entities to staging
        ReplenishStagingFromOverflow(currentTime);

        // Log state after merge attempt
        LogCurrentQueueStates(currentTime, "AFTER MERGE ATTEMPT");
    }

    private List<Entity> ConsumeRequiredEntities()
    {
        var consumedList = new List<Entity>();
        for (int i = 0; i < RequiredPartTypes.Count; i++)
        {
            string partType = RequiredPartTypes[i];
            int requiredQty = RequiredQuantities[i];

            for (int j = 0; j < requiredQty; j++)
            {
                if (mergingQueues.ContainsKey(partType) && mergingQueues[partType].Count > 0)
                {
                    Entity consumed = mergingQueues[partType][0];
                    mergingQueues[partType].RemoveAt(0);
                    consumedList.Add(consumed);
                }
            }
        }
        return consumedList;
    }

    private void ReplenishStagingFromOverflow(float currentTime)
    {
        // After consuming components, check if we can move overflow entities to staging
        for (int i = 0; i < RequiredPartTypes.Count; i++)
        {
            string partType = RequiredPartTypes[i];
            int requiredQty = RequiredQuantities[i];
            int currentQty = mergingQueues.ContainsKey(partType) ? mergingQueues[partType].Count : 0;
            int needed = requiredQty - currentQty;

            if (needed > 0 && waitingQueues.ContainsKey(partType) && waitingQueues[partType].Count > 0)
            {
                int toMove = Math.Min(needed, waitingQueues[partType].Count);
                for (int j = 0; j < toMove; j++)
                {
                    Entity entity = waitingQueues[partType][0];
                    waitingQueues[partType].RemoveAt(0);
                    mergingQueues[partType].Add(entity);
                    SimLogger.Log(currentTime, $"NODE {NodeId}: Moved {partType} #{entity.Id} from OVERFLOW to STAGING");
                }
            }
        }
    }

    protected override void RequestWorkerForEntity(Entity entity, float currentTime, float setupDuration)
    {
        // Ensure queues exist for this entity type
        EnsureQueuesExistForType(entity.TypeName);

        // Add entity to waiting-for-worker queue
        entitiesWaitingForWorker[entity.TypeName].Add(entity);

        float processDuration = ProcessingTimeSampler();
        float totalDuration = processDuration + setupDuration;

        // Create task details and task
        var taskDetails = new TaskDetails(entity, this, Task.TaskType.MERGE, totalDuration, this.NodeId);
        var task = new Task(Task.TaskType.MERGE, entity, this, currentTime, totalDuration, taskDetails);

        TrackBOMAssembly(currentTime, totalDuration);
        SimLogger.Log(currentTime, $"NODE {NodeId}: Requested worker for MERGING Entity #{entity.Id}. Task: {task.Type}, Duration: {totalDuration:F2}");
        simulator.RequestTask(task);
    }

    public void HandleProcessComplete(Entity entity, float currentTime, object details)
    {
        SimLogger.Log(currentTime, $"NODE {NodeId}: Process complete for Entity #{entity.Id} ({entity.TypeName})");

        if (details is TaskDetails taskDetails)
        {
            AddToCumulativeServiceTime(taskDetails.Duration, entity.TypeName);
            simulator.WorkerPool.ReleaseWorker(taskDetails.WorkerId);
        }

        // This will now properly handle component consumption vs product routing
        HandleDeparture(entity, currentTime);

        // Try to start another assembly after this one completes
        TryAssemble(currentTime);

        // Log state after process completion
        LogCurrentQueueStates(currentTime, $"AFTER PROCESS COMPLETE - Entity #{entity.Id}");
    }

    protected override void HandleDeparture(Entity entity, float currentTime)
    {
        // --- DEBUG LOGGING ---
        SimLogger.Log(currentTime, $"[HANDLE_DEPARTURE] {NodeId} - Entity #{entity.Id} ({entity.TypeName}) departing");
        SimLogger.Log(currentTime, $"[HANDLE_DEPARTURE] {NodeId} - entitiesBeingServed before removal: {entitiesBeingServed.Count}");
        SimLogger.Log(currentTime, $"[HANDLE_DEPARTURE] {NodeId} - List contents before: [{string.Join(", ", entitiesBeingServed.Select(e => $"#{e.Id}"))}]");

        entitiesBeingServed.Remove(entity);

        SimLogger.Log(currentTime, $"[HANDLE_DEPARTURE] {NodeId} - entitiesBeingServed after removal: {entitiesBeingServed.Count}");
        SimLogger.Log(currentTime, $"[HANDLE_DEPARTURE] {NodeId} - List contents after: [{string.Join(", ", entitiesBeingServed.Select(e => $"#{e.Id}"))}]");

        this.LastProcessedTypeName = entity.TypeName;

        // If it's a raw component, consume it and attempt only a full‐BOM merge
        if (RequiredPartTypes.Contains(entity.TypeName))
        {
            SimLogger.Log(currentTime,
                $"[MERGE_CONSUME] {NodeId} - Component {entity.TypeName} #{entity.Id} was CONSUMED in merge process");
            simulator.DestroyEntityVisual(entity.Id);

            // only try to assemble if we now have a complete BOM
            TryAssemble(currentTime);
            UpdateAllEntityVisuals();
            return;
        }

        // Otherwise it's an assembled product — route it on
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

        // after routing a final product, only start a new merge if we truly have all parts
        TryAssemble(currentTime);
        UpdateAllEntityVisuals();
    }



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

    protected override Entity CreateMergedEntity(float currentTime)
    {
        // Find the output entity type
        var outputEntityType = simulator.GetAvailableEntityTypes()
            .FirstOrDefault(t => t.Name == OutputPartType);

        if (outputEntityType == null)
        {
            SimLogger.Log(currentTime, $"NODE {NodeId}: ERROR - Output part type '{OutputPartType}' not found!");
            return null;
        }

        // Create the merged entity
        var mergedEntity = new Entity(outputEntityType)
        {
            CreationTime = currentTime,
            ProcessStepIndex = 0,  // Entity is created AT the first step of its journey
            OrderId = (int)(currentTime * 1000) + UnityEngine.Random.Range(0, 1000)
        };

        // Create visual for the merged entity
        if (simulator.config.EnableVisualsAndLogs)
        {
            simulator.InstantiateEntityVisual(mergedEntity);

            // Position at this node initially
            if (_nodeVisualizer != null)
            {
                var allTypes = simulator.GetAvailableEntityTypes();
                int typeIndex = Mathf.Max(0, allTypes.FindIndex(t => t.Name == mergedEntity.Type.Name));
                Vector3 nodePos = _nodeVisualizer.GetPositionForEntity(mergedEntity, -1, typeIndex, allTypes.Count);
                simulator.UpdateEntityVisualTarget(mergedEntity.Id, nodePos, mergedEntity.Type.VisualColor);
            }
        }

        SimLogger.Log(currentTime, $"NODE {NodeId}: Created merged entity {mergedEntity.TypeName} #{mergedEntity.Id}");
        return mergedEntity;
    }

    public override int CurrentQueueSize
    {
        get
        {
            // Total queue size includes both staging and overflow
            int stagingCount = mergingQueues.Values.Sum(q => q.Count);
            int overflowCount = waitingQueues.Values.Sum(q => q.Count);
            return stagingCount + overflowCount;
        }
    }

    public override void UpdateAllEntityVisuals()
    {
        if (!simulator.config.EnableVisualsAndLogs || _nodeVisualizer == null) return;

        var allTypes = simulator.GetAvailableEntityTypes();
        int totalTypes = allTypes.Count > 0 ? allTypes.Count : 1;

        // Update visuals for entities being served
        foreach (var entity in entitiesBeingServed)
        {
            int typeIndex = Mathf.Max(0, allTypes.FindIndex(t => t.Name == entity.Type.Name));
            Vector3 pos = _nodeVisualizer.GetPositionForEntity(entity, -1, typeIndex, totalTypes);
            simulator.UpdateEntityVisualTarget(entity.Id, pos, entity.Type.VisualColor);
        }

        // Update visuals for entities waiting for worker
        foreach (var kvp in entitiesWaitingForWorker)
        {
            string typeName = kvp.Key;
            var entities = kvp.Value;
            int typeIndex = Mathf.Max(0, allTypes.FindIndex(t => t.Name == typeName));

            for (int i = 0; i < entities.Count; i++)
            {
                Vector3 pos = _nodeVisualizer.GetPositionForEntity(entities[i], i, typeIndex, totalTypes);
                simulator.UpdateEntityVisualTarget(entities[i].Id, pos, entities[i].Type.VisualColor);
            }
        }

        // Update visuals for staging queues (mergingQueues)
        int totalPositionOffset = entitiesWaitingForWorker.Values.Sum(list => list.Count);
        foreach (var kvp in mergingQueues)
        {
            string typeName = kvp.Key;
            var entities = kvp.Value;
            int typeIndex = Mathf.Max(0, allTypes.FindIndex(t => t.Name == typeName));

            for (int i = 0; i < entities.Count; i++)
            {
                Vector3 pos = _nodeVisualizer.GetPositionForEntity(entities[i], totalPositionOffset + i, typeIndex, totalTypes);
                simulator.UpdateEntityVisualTarget(entities[i].Id, pos, entities[i].Type.VisualColor);
            }
            totalPositionOffset += entities.Count;
        }

        // Update visuals for overflow queues (waitingQueues)
        foreach (var kvp in waitingQueues)
        {
            string typeName = kvp.Key;
            var entities = kvp.Value;
            int typeIndex = Mathf.Max(0, allTypes.FindIndex(t => t.Name == typeName));

            for (int i = 0; i < entities.Count; i++)
            {
                Vector3 pos = _nodeVisualizer.GetPositionForEntity(entities[i], totalPositionOffset + i, typeIndex, totalTypes);
                simulator.UpdateEntityVisualTarget(entities[i].Id, pos, entities[i].Type.VisualColor);
            }
            totalPositionOffset += entities.Count;
        }

        UpdateVisuals();
    }

    public override void Reset()
    {
        base.Reset();
        mergingQueues.Clear();
        componentArrivalTimes.Clear();
        mergeStats = new MergeNodeStats();
        InitializeMergeStats();
    }
}