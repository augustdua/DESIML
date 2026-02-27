// In Assets/Scripts/SourceNode.cs (ENHANCED WITH BATCH MODE)

using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class SourceNode : BaseNode
{
    private Dictionary<string, float> entityArrivalRates = new Dictionary<string, float>();
    private List<EntityType> availableEntityTypes = new List<EntityType>();
    private int totalEntitiesCreated = 0;

    // NEW: Batch mode support
    public bool BatchModeEnabled { get; private set; } = false;
    private bool arrivalsDisabled = false;

    public override void Initialize(SimulationEngine sim)
    {
        base.Initialize(sim);
        availableEntityTypes = sim.GetAvailableEntityTypes();
        entityArrivalRates = ManufacturingPartTypes.GetArrivalRates();
        totalEntitiesCreated = 0;
        Debug.Log($"[SourceNode] Initialized with {availableEntityTypes.Count} entity types.");
    }

    public override void Start()
    {
        if (arrivalsDisabled || BatchModeEnabled)
        {
            Debug.Log("[SourceNode] Batch mode active - exponential arrivals disabled");
            return;
        }

        foreach (var entityType in availableEntityTypes)
        {
            ScheduleNextArrival(entityType, 0f);
        }
        float totalRate = entityArrivalRates.Values.Sum();
        Debug.Log($"[SourceNode] Started arrival processes. Total system rate: {totalRate:F2} parts/time unit");
    }

    /// <summary>
    /// Disable exponential arrivals for batch mode
    /// </summary>
    public void DisableArrivals()
    {
        arrivalsDisabled = true;
        Debug.Log("[SourceNode] Exponential arrivals disabled - batch mode active");
    }

    /// <summary>
    /// Enable batch mode (prevents exponential arrivals)
    /// </summary>
    public void EnableBatchMode()
    {
        BatchModeEnabled = true;
        arrivalsDisabled = true;
        Debug.Log("[SourceNode] Batch mode enabled - no automatic entity generation");
    }

    /// <summary>
    /// Re-enable exponential arrivals (disable batch mode)
    /// </summary>
    public void EnableExponentialArrivals()
    {
        arrivalsDisabled = false;
        BatchModeEnabled = false;
        Debug.Log("[SourceNode] Exponential arrivals re-enabled");

        // Restart arrival scheduling from current time
        float currentTime = simulator.CurrentTime;
        foreach (var entityType in availableEntityTypes)
        {
            ScheduleNextArrival(entityType, currentTime);
        }
    }

    private void ScheduleNextArrival(EntityType entityType, float currentTime)
    {
        // Skip if arrivals are disabled (batch mode)
        if (arrivalsDisabled || BatchModeEnabled) return;

        if (!entityArrivalRates.TryGetValue(entityType.Name, out float arrivalRate))
        {
            // Skip child parts - they don't arrive independently
            return;
        }

        float interArrivalTime = Samplers.ExponentialSampler(arrivalRate)();
        float nextArrivalTime = currentTime + interArrivalTime;

        if (nextArrivalTime >= simulator.config.SimMaxTime) return;

        Entity newEntity = new Entity(entityType) { CreationTime = nextArrivalTime };
        totalEntitiesCreated++;

        simulator.ScheduleEvent(new Event(nextArrivalTime, "ENTITY_GENERATION", newEntity, this.NodeId));
    }

    public void HandleEntityGeneration(Entity entity, float currentTime)
    {
        simulator.LogAnimationEvent("ENTITY_CREATED", entity.Id, NodeId);

        // Get the first step in the entity's personal process plan.
        List<string> processPlan = entity.Type.ProcessPlan;
        if (processPlan == null || processPlan.Count == 0)
        {
            Debug.LogError($"Entity {entity.Id} (Type: {entity.TypeName}) has no ProcessPlan defined!");
            return;
        }
        string firstNodeId = processPlan[0];

        // Instantiate the visual and move it to the entrance of that first node.
        if (simulator.config.EnableVisualsAndLogs)
        {
            simulator.InstantiateEntityVisual(entity);
            if (simulator.TryGetNodeVisualizer(firstNodeId, out var nextViz))
            {
                var allTypes = simulator.GetAvailableEntityTypes();
                int typeIndex = Mathf.Max(0, allTypes.FindIndex(t => t.Name == entity.Type.Name));
                Vector3 nextPos = nextViz.GetPositionForEntity(entity, 0, typeIndex, allTypes.Count);
                simulator.UpdateEntityVisualTarget(entity.Id, nextPos, entity.Type.VisualColor);
            }
        }

        // Schedule its logical arrival at the first node.
        simulator.ScheduleEvent(new Event(currentTime, "ARRIVAL", entity, firstNodeId));

        // Schedule the next arrival for this type of entity (only if not in batch mode).
        ScheduleNextArrival(entity.Type, currentTime);
    }

    /// <summary>
    /// Manually create and schedule a batch entity (for batch mode)
    /// </summary>
    public void CreateBatchEntity(string entityTypeName, float arrivalTime, string targetNodeId = null)
    {
        var entityType = availableEntityTypes.Find(t => t.Name == entityTypeName);
        if (entityType == null)
        {
            Debug.LogError($"[SourceNode] EntityType '{entityTypeName}' not found for batch creation!");
            return;
        }

        Entity batchEntity = new Entity(entityType) { CreationTime = arrivalTime };
        totalEntitiesCreated++;

        // Use target node if specified, otherwise use the entity's process plan
        string destinationNodeId = targetNodeId;
        if (string.IsNullOrEmpty(destinationNodeId))
        {
            List<string> processPlan = entityType.ProcessPlan;
            if (processPlan != null && processPlan.Count > 0)
            {
                destinationNodeId = processPlan[0];
            }
            else
            {
                Debug.LogError($"[SourceNode] No destination for batch entity {entityTypeName}!");
                return;
            }
        }

        // Create visual if enabled
        if (simulator.config.EnableVisualsAndLogs)
        {
            simulator.InstantiateEntityVisual(batchEntity);
            if (simulator.TryGetNodeVisualizer(destinationNodeId, out var nextViz))
            {
                var allTypes = simulator.GetAvailableEntityTypes();
                int typeIndex = Mathf.Max(0, allTypes.FindIndex(t => t.Name == entityType.Name));
                Vector3 nextPos = nextViz.GetPositionForEntity(batchEntity, 0, typeIndex, allTypes.Count);
                simulator.UpdateEntityVisualTarget(batchEntity.Id, nextPos, entityType.VisualColor);
            }
        }

        // Schedule arrival
        simulator.ScheduleEvent(new Event(arrivalTime, "ARRIVAL", batchEntity, destinationNodeId));

        Debug.Log($"[SourceNode] Created batch entity {entityTypeName}#{batchEntity.Id} -> {destinationNodeId} at time {arrivalTime:F2}");
    }

    protected override void RequestWorkerForEntity(Entity entity, float currentTime, float setupDuration)
    {
        // Source node doesn't use workers, so this is intentionally blank.
    }

    public override string GetStatistics()
    {
        var rateInfo = string.Join(", ", entityArrivalRates.Select(kvp => $"{kvp.Key}:{kvp.Value:F2}"));
        string modeInfo = BatchModeEnabled ? " [BATCH MODE]" : arrivalsDisabled ? " [DISABLED]" : " [EXPONENTIAL]";
        return $"{NodeId}: TotalCreated={totalEntitiesCreated}{modeInfo}, Rates=[{rateInfo}]";
    }
}