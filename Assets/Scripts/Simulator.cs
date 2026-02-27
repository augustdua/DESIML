// Simulator.cs (updated with missing methods in SimulationEngine)
using UnityEngine;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Unity.MLAgents;
using static Simulator;
// REMOVE THIS LINE - it's causing the TData error:
// using static UnityEditor.Rendering.CoreEditorDrawer<TData>;

public class Simulator : MonoBehaviour
{
    public static Simulator Instance { get; private set; }

    [Header("Simulation Speed")]
    [Range(0.001f, 1.0f)]
    public float EventDelay = 0.01f;

    [Header("Experiment Control")]
    public bool EnableVisualsAndLogs = true;
    public bool EnableRL = false;
    public int NumberOfReplications = 10;
    public float SimMaxTime = 2000f;

    [Header("System Configuration")]
    public BaseNode.QueueDiscipline NodeQueueDiscipline = BaseNode.QueueDiscipline.Priority;
    public SchedulingPolicy workerSchedulingPolicy = SchedulingPolicy.FirstComeFirstServed;
    public int TotalSharedWorkers = 10;
    public int TotalSharedTrolleys = 3;

    [Header("Scene References (for Visual Mode)")]
    public List<NodeVisualizer> SceneNodeVisualizers;
    public Transform entitiesContainer;
    public GameObject entityPrefab;
    public Transform workersContainer;
    public Transform workerHomeLocation;
    public GameObject workerPrefab;

    public enum SchedulingPolicy
    {
        FirstComeFirstServed,
        ShortestProcessingTime
    }

    private readonly Dictionary<int, EntityVisualizer> _activeVisualizers = new Dictionary<int, EntityVisualizer>();
    private readonly List<ReplicationStats> allReplicationResults = new List<ReplicationStats>();

    // Add these fields to your Simulator class (in the header section):

    [Header("Arrival Mode Configuration")]
    [SerializeField] private bool useBatchMode = true;
    [SerializeField] private bool useExponentialArrivals = false;

    [Header("Batch Mode Settings")]
    [SerializeField] private float batchStartTime = 0.1f;
    [SerializeField] private float arrivalSpacing = 0.02f;
    [SerializeField]
    private List<BatchConfiguration> batchConfigurations = new List<BatchConfiguration>
{
    new BatchConfiguration { PartTypeName = "SimplePart", Quantity = 35, TargetNodeId = "LC_Load" },
    new BatchConfiguration { PartTypeName = "MediumPart", Quantity = 35, TargetNodeId = "LC_Load" },
    new BatchConfiguration { PartTypeName = "ComplexPart", Quantity = 35, TargetNodeId = "LC_Load" }
};

    [System.Serializable]
    public class BatchConfiguration
    {
        public string PartTypeName;
        public int Quantity;
        public string TargetNodeId = "LC_Load";
    }

    // Add these methods to your Simulator class:

    /// <summary>
    /// Enable batch mode - disables exponential arrivals
    /// </summary>
    public void EnableBatchMode()
    {
        useBatchMode = true;
        useExponentialArrivals = false;
        Debug.Log("Simulator: Batch mode enabled - exponential arrivals will be disabled");
    }

    /// <summary>
    /// Enable exponential arrivals - disables batch mode
    /// </summary>
    public void EnableExponentialArrivals()
    {
        useBatchMode = false;
        useExponentialArrivals = true;
        Debug.Log("Simulator: Exponential arrivals enabled - batch mode disabled");
    }

    /// <summary>
    /// Create batch entities for batch mode
    /// </summary>
    public void CreateBatchEntities(SimulationEngine simEngine)
    {
        if (!useBatchMode) return;

        // --- ADDED FOR DEBUGGING ---
        var sb = new StringBuilder();
        sb.AppendLine("===== Creating Batch Entities (DEBUG) =====");
        sb.AppendLine($"| Batch Start Time: {batchStartTime:F4}, Arrival Spacing: {arrivalSpacing:F4}");
        sb.AppendLine("-----------------------------------------");
        // --- END DEBUGGING ADDITION ---

        float currentArrivalTime = batchStartTime;
        int totalEntities = 0;

        foreach (var batchConfig in batchConfigurations)
        {
            Debug.Log($"Creating batch: {batchConfig.Quantity} x {batchConfig.PartTypeName} -> {batchConfig.TargetNodeId}");

            for (int i = 0; i < batchConfig.Quantity; i++)
            {
                CreateBatchEntity(simEngine, batchConfig.PartTypeName, currentArrivalTime, batchConfig.TargetNodeId);
                currentArrivalTime += arrivalSpacing;
                totalEntities++;
            }
        }

        Debug.Log($"Total batch entities created: {totalEntities}");
        Debug.Log($"Arrival window: {batchStartTime:F2} to {currentArrivalTime:F2} time units");
    }

    /// <summary>
    /// Create a single batch entity
    /// </summary>
    private void CreateBatchEntity(SimulationEngine simEngine, string partTypeName, float arrivalTime, string targetNodeId)
    {
        var entityTypes = simEngine.GetAvailableEntityTypes();
        var entityType = entityTypes.Find(t => t.Name == partTypeName);

        if (entityType == null)
        {
            Debug.LogError($"Simulator: EntityType '{partTypeName}' not found for batch creation!");
            return;
        }

        // Create entity
        var entity = new Entity(entityType)
        {
            CreationTime = arrivalTime,
            OrderId = (int)(arrivalTime * 1000) + UnityEngine.Random.Range(0, 1000),
            ProcessStepIndex = 0
        };

        // Create visual if enabled
        if (EnableVisualsAndLogs)
        {
            InstantiateEntityVisual(entity, simEngine);

            // Position entity at target node
            if (simEngine.TryGetNodeVisualizer(targetNodeId, out var targetViz))
            {
                var allTypes = simEngine.GetAvailableEntityTypes();
                int typeIndex = allTypes.FindIndex(t => t.Name == entityType.Name);
                Vector3 targetPos = targetViz.GetPositionForEntity(entity, 0, Mathf.Max(0, typeIndex), allTypes.Count);
                UpdateEntityVisualTarget(entity.Id, targetPos, entityType.VisualColor);
            }
        }

        // Schedule arrival event
        simEngine.ScheduleEvent(new Event(arrivalTime, "ARRIVAL", entity, targetNodeId));

        Debug.Log($"[BATCH] Scheduled {partTypeName}#{entity.Id} -> {targetNodeId} at time {arrivalTime:F2}");
    }

    /// <summary>
    /// Get batch mode status
    /// </summary>
    public bool IsBatchModeEnabled() => useBatchMode;

    /// <summary>
    /// Get exponential arrivals status
    /// </summary>
    public bool IsExponentialArrivalsEnabled() => useExponentialArrivals;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
        }
        else
        {
            Instance = this;
        }
    }

    void Start()
    {
        SimLogger.Initialize();

        // Fix: Check EnableRL flag directly instead of RLManager.Instance
        bool isRlActive = EnableRL;

        if (isRlActive)
        {
            Debug.Log("===== RL MODE ACTIVE - SIMULATOR LOOPS DISABLED =====");
            return;
        }
        // Visual vs headless now respects both visuals and RL toggle
        if (EnableVisualsAndLogs)
        {
            Debug.Log("===== STARTING SIMULATION IN VISUAL MODE =====");
            StartCoroutine(RunVisualReplication());
        }
        else
        {
            Debug.Log($"===== STARTING {NumberOfReplications} HEADLESS SIMULATION RUNS =====");
            StartCoroutine(RunAllHeadlessReplications());
        }
    }

    void OnDestroy()
    {
        SimLogger.Close();
    }

    private IEnumerator RunAllHeadlessReplications()
    {
        Debug.Log("Starting headless replications.");
        int progressInterval = Mathf.Max(1, NumberOfReplications / 10);
        for (int i = 0; i < NumberOfReplications; i++)
        {
            bool isRlActive = EnableRL && RLManager.Instance != null;
            var simInstance = new SimulationEngine(this, isRlActive);
            IEnumerator simCoroutine = simInstance.Run();
            while (simCoroutine.MoveNext())
            {
                if (simCoroutine.Current != null)
                {
                    yield return simCoroutine.Current;
                }
            }
            allReplicationResults.Add(simInstance.GetResults());
            if ((i + 1) % progressInterval == 0 && (i + 1) < NumberOfReplications)
            {
                GenerateIntermediateReport(i + 1);
            }
            yield return null;
        }
        GenerateFinalReport();
        Debug.Log("===== ALL SIMULATION RUNS COMPLETE =====");
    }

    // FIXED: Add the missing RunVisualReplication method back to Simulator class
    private IEnumerator RunVisualReplication()
    {
        SimLogger.Log(0f, "[DEBUG] RunVisualReplication coroutine started");

        bool isRlActive = EnableRL;
        SimLogger.Log(0f, $"[DEBUG] RL Active: {isRlActive}");

        var simInstance = new SimulationEngine(this, isRlActive);

        SimLogger.Log(0f, $"[DEBUG] SimulationEngine created. About to start Run() coroutine...");

        yield return StartCoroutine(simInstance.Run());

        SimLogger.Log(simInstance.CurrentTime, "[DEBUG] SimulationEngine.Run() completed, generating final report");

        allReplicationResults.Add(simInstance.GetResults());
        GenerateFinalReport();
        Debug.Log("===== VISUAL SIMULATION RUN COMPLETE =====");
    }

    private void GenerateFinalReport()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"\n\n=============== ENHANCED SIMULATION REPORT ({(EnableVisualsAndLogs ? "1 Visual Run" : $"{NumberOfReplications} Headless Runs")}) ================");
        sb.AppendLine($"System Config: Push System, Workers={TotalSharedWorkers}, Trolleys={TotalSharedTrolleys}, Policy={workerSchedulingPolicy}");
        sb.AppendLine($"Simulation Time per Replication: {SimMaxTime} time units");
        sb.AppendLine("----------------------------------------------------");
        sb.AppendLine("SYSTEM-WIDE RESULTS BY ENTITY TYPE:");
        sb.AppendLine("----------------------------------------------------");

        if (allReplicationResults.Count == 0)
        {
            sb.AppendLine("No results to report.");
            Debug.Log(sb.ToString());
            return;
        }

        // Get all entity types that were completed
        var allEntityTypes = new HashSet<string>();
        foreach (var result in allReplicationResults)
        {
            foreach (var typeName in result.ThroughputByType.Keys)
            {
                allEntityTypes.Add(typeName);
            }
        }

        // Report system-wide statistics by type
        foreach (var typeName in allEntityTypes.OrderBy(t => t))
        {
            var throughputs = allReplicationResults
                .Where(r => r.ThroughputByType.ContainsKey(typeName))
                .Select(r => r.ThroughputByType[typeName]).ToList();

            var sojournTimes = allReplicationResults
                .Where(r => r.AverageSojournTimeByType.ContainsKey(typeName))
                .Select(r => r.AverageSojournTimeByType[typeName]).ToList();

            if (throughputs.Any())
            {
                float avgThroughput = throughputs.Average();
                float avgSojournTime = sojournTimes.Any() ? sojournTimes.Average() : 0;

                sb.AppendLine($"[{typeName}]");
                sb.AppendLine($"  - Average Throughput: {avgThroughput:F4} parts/time unit");
                sb.AppendLine($"  - Average Sojourn Time: {avgSojournTime:F2} time units");
                sb.AppendLine($"  - Little's Law Check (L = λW): {avgThroughput * avgSojournTime:F2}");
                sb.AppendLine();
            }
        }

        // Overall system totals
        float totalAvgThroughput = allReplicationResults.Average(r => r.SystemThroughput);
        float totalAvgSojournTime = allReplicationResults.Average(r => r.AverageSojournTime);
        sb.AppendLine("OVERALL SYSTEM TOTALS:");
        sb.AppendLine($"  - Total System Throughput: {totalAvgThroughput:F4} parts/time unit");
        sb.AppendLine($"  - Overall Average Sojourn Time: {totalAvgSojournTime:F2} time units");
        sb.AppendLine($"  - Little's Law Check: {totalAvgThroughput * totalAvgSojournTime:F2}");

        sb.AppendLine("\n----------------------------------------------------");
        sb.AppendLine("NODE-SPECIFIC RESULTS BY ENTITY TYPE:");
        sb.AppendLine("----------------------------------------------------");

        var orderedNodeIDs = new List<string> {
        "LC_Load", "LaserCutting_Machine", "LC_Unload", "Transport_LC",
        "PP_Load", "PowerPress_Machine", "PP_Unload", "Transport_PP_to_CNC",
        "CNC_Load", "CNCBending_Machine", "CNC_Unload",
        "WeldingStation_Load", "WeldingStation_Machine", "WeldingStation_Unload"
    };

        foreach (var nodeId in orderedNodeIDs)
        {
            var nodeResults = allReplicationResults
                .Where(r => r.DetailedNodeStatistics.ContainsKey(nodeId))
                .Select(r => r.DetailedNodeStatistics[nodeId])
                .ToList();

            if (!nodeResults.Any()) continue;

            sb.AppendLine($"[{nodeId}]");

            if (nodeId == "WeldingStation_Machine")
            {
                sb.AppendLine($"    MERGE NODE - BOM ASSEMBLY STATISTICS:");

                var mergeStats = allReplicationResults
                    .Where(r => r.MergeNodeStatistics.ContainsKey(nodeId))
                    .Select(r => r.MergeNodeStatistics[nodeId])
                    .FirstOrDefault();

                if (mergeStats != null)
                {
                    float actualSimTime = mergeStats.TotalSimulationTime;
                    float bomAssemblyRate = mergeStats.BOMStats.GetBOMAssemblyRate(actualSimTime);
                    float serverUtilization = mergeStats.BOMStats.GetServerUtilization(actualSimTime);
                    float idleTime = (1.0f - serverUtilization) * 100f;

                    sb.AppendLine($"      - Complete BOMs Created: {mergeStats.BOMStats.CompleteBOMsCreated}");
                    sb.AppendLine($"      - BOM Assembly Rate: {bomAssemblyRate:F4} products/time unit");
                    sb.AppendLine($"      - Server Utilization: {serverUtilization:P2}");
                    sb.AppendLine($"      - Time Idle Due to Incomplete BOMs: {idleTime:F1}%");
                    sb.AppendLine();

                    sb.AppendLine($"    COMPONENT FLOW ANALYSIS:");
                    foreach (var componentStats in mergeStats.ComponentStats.OrderBy(kvp => kvp.Key))
                    {
                        string componentType = componentStats.Key;
                        var stats = componentStats.Value;
                        float avgFlowTime = stats.GetAverageFlowTime();

                        sb.AppendLine($"      - {componentType}: Avg Flow Time: {avgFlowTime:F1} time units, Components Consumed: {stats.ComponentsConsumed}");
                    }
                    sb.AppendLine();

                    sb.AppendLine($"    RESOURCE ANALYSIS:");
                    string limitingComponent = mergeStats.GetLimitingComponent();
                    sb.AppendLine($"      - Limiting Component: {limitingComponent} (longest flow time)");

                    var componentBalance = mergeStats.GetComponentBalance();
                    string balanceInfo = string.Join(", ", componentBalance.Select(kvp => $"{kvp.Key}:{kvp.Value}"));
                    sb.AppendLine($"      - Components Currently in System: {balanceInfo}");
                    sb.AppendLine($"      - BOM Assembly Efficiency: {serverUtilization:P1} (server busy time)");
                }
                else
                {
                    sb.AppendLine($"      - No merge node statistics available");
                }
            }
            else
            {
                var nodeEntityTypes = new HashSet<string>();
                foreach (var nodeResult in nodeResults)
                {
                    foreach (var typeName in nodeResult.StatsByType.Keys)
                    {
                        nodeEntityTypes.Add(typeName);
                    }
                }

                foreach (var typeName in nodeEntityTypes.OrderBy(t => t))
                {
                    var typeStatsAtNode = nodeResults
                        .Where(nr => nr.StatsByType.ContainsKey(typeName))
                        .Select(nr => nr.StatsByType[typeName])
                        .ToList();

                    if (typeStatsAtNode.Any())
                    {
                        float actualSimTime = nodeResults.First().TotalSimulationTime;
                        float avgUtilization = typeStatsAtNode.Average(ts => ts.GetUtilization(actualSimTime, 1));
                        float avgQueueLength = typeStatsAtNode.Average(ts => ts.GetAverageQueueLength(actualSimTime));
                        float avgQueueWaitTime = typeStatsAtNode.Average(ts => ts.GetAverageQueueWaitTime());
                        float avgServiceTime = typeStatsAtNode.Average(ts => ts.GetAverageServiceTime());
                        int totalProcessed = (int)typeStatsAtNode.Average(ts => ts.totalEntitiesServed);

                        sb.AppendLine($"    {typeName}:");
                        sb.AppendLine($"      - Entities Processed: {totalProcessed}");
                        sb.AppendLine($"      - Avg Queue Length: {avgQueueLength:F3}");
                        sb.AppendLine($"      - Avg Queue Wait Time: {avgQueueWaitTime:F3}");
                        sb.AppendLine($"      - Avg Service Time: {avgServiceTime:F3}");
                        sb.AppendLine($"      - Utilization: {avgUtilization:P2}");
                    }
                }
            }

            float overallUtil = allReplicationResults.Average(r =>
                r.NodeStatistics.ContainsKey(nodeId) ? r.NodeStatistics[nodeId].Utilization : 0);
            float overallQueueLength = allReplicationResults.Average(r =>
                r.NodeStatistics.ContainsKey(nodeId) ? r.NodeStatistics[nodeId].AvgQueueLength : 0);
            float overallQueueTime = allReplicationResults.Average(r =>
                r.NodeStatistics.ContainsKey(nodeId) ? r.NodeStatistics[nodeId].AvgTimeInQueue : 0);

            sb.AppendLine($"    OVERALL NODE STATISTICS:");
            sb.AppendLine($"      - Overall Utilization: {overallUtil:P2}");
            sb.AppendLine($"      - Overall Avg Queue Length: {overallQueueLength:F3}");
            sb.AppendLine($"      - Overall Avg Queue Time: {overallQueueTime:F3}");
            sb.AppendLine();
        }

        sb.AppendLine("====================================================\n");
        Debug.Log(sb.ToString());
    }

    public void InstantiateEntityVisual(Entity entity, SimulationEngine simEngine)
    {
        if (!EnableVisualsAndLogs || entityPrefab == null) return;
        GameObject entityGO = Instantiate(entityPrefab, entitiesContainer);
        EntityVisualizer viz = entityGO.GetComponent<EntityVisualizer>();
        if (viz != null)
        {
            viz.Initialize(entity, simEngine);
            _activeVisualizers[entity.Id] = viz;
        }
    }

    public void InstantiateWorkerVisual(Worker worker, SimulationEngine simEngine)
    {
        if (!EnableVisualsAndLogs || workerPrefab == null) return;
        GameObject workerGO = Instantiate(workerPrefab, workerHomeLocation.position, Quaternion.identity, workersContainer);
        workerGO.name = $"WorkerVisual_{worker.Id}";
        WorkerVisualizer viz = workerGO.GetComponent<WorkerVisualizer>();
        if (viz != null)
        {
            viz.Initialize(worker, simEngine);
        }
    }

    public void UpdateEntityVisualTarget(int entityId, Vector3 targetPosition, Color targetColor)
    {
        if (!EnableVisualsAndLogs) return;
        if (_activeVisualizers.TryGetValue(entityId, out var viz))
        {
            viz.SetTarget(targetPosition, targetColor);
            //viz.ForceInstantMove();   // <— Teleport instantly
        }
    }

    public void UpdateWorkerVisualTarget(int workerId, Vector3 targetPosition)
    {
        if (!EnableVisualsAndLogs) return;
        var workerGO = workersContainer.Find($"WorkerVisual_{workerId}");
        if (workerGO == null) return;
        var viz = workerGO.GetComponent<WorkerVisualizer>();
        if (viz != null)
            viz.SetTarget(targetPosition);
    }

    public void DestroyEntityVisual(int entityId)
    {
        if (!EnableVisualsAndLogs) return;
        if (_activeVisualizers.TryGetValue(entityId, out EntityVisualizer viz))
        {
            _activeVisualizers.Remove(entityId);
            Destroy(viz.gameObject);
        }
    }

    private void GenerateIntermediateReport(int completedReplications)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"\n--- INTERMEDIATE REPORT: {completedReplications}/{NumberOfReplications} Replications Complete ---");
        if (allReplicationResults.Count == 0) return;
        float avgThroughput = allReplicationResults.Average(r => r.SystemThroughput);
        float avgSojournTime = allReplicationResults.Average(r => r.AverageSojournTime);
        sb.AppendLine($"--> Current Avg Throughput: {avgThroughput:F4}");
        sb.AppendLine($"--> Current Avg Sojourn Time: {avgSojournTime:F2}");
        Debug.Log(sb.ToString());
    }

    public void GenerateReportForRLEpisode(ReplicationStats rl_results)
    {
        allReplicationResults.Clear();
        allReplicationResults.Add(rl_results);
        GenerateFinalReport();
    }
}


public class SimulationEngine
{
    public float CurrentTime { get; private set; }
    public List<Event> eventQueue = new List<Event>();
    public readonly Dictionary<string, BaseNode> nodes = new Dictionary<string, BaseNode>();
    private readonly Dictionary<string, NodeVisualizer> nodeVisualizers = new Dictionary<string, NodeVisualizer>();
    public WorkerPool WorkerPool { get; private set; }
    public TrolleyPool TrolleyPool { get; private set; }
    public Simulator config;
    public Transform workerHomeLocation { get; private set; }
    private bool _useRL = false;
    private readonly List<Task> _pendingTasks = new List<Task>();
    private readonly SchedulingPolicy _schedulingPolicy;
    private List<EntityType> availableEntityTypes = new List<EntityType>();
    public bool IsDone { get; private set; } = false;
    private int _consecutiveEmptyBatches = 0;

    public SimulationEngine(Simulator simulator, bool useRL = false)
    {
        this.config = simulator;
        this._schedulingPolicy = simulator.workerSchedulingPolicy;
        this._useRL = useRL;
        Entity.ResetCounter();
        Task.ResetCounter();
        InitializeModel();
    }

    public void UpdateEntityVisualTarget(int entityId, Vector3 position, Color color)
    {
        if (config != null)
        {
            config.UpdateEntityVisualTarget(entityId, position, color);
        }
    }

    public void InitializeEntityTypes()
    {
        availableEntityTypes = ManufacturingPartTypes.ConvertToEntityTypes();
        if (!ManufacturingPartTypes.ValidateConfiguration())
        {
            Debug.LogError("Entity type configuration is invalid!");
            return;
        }
        Debug.Log($"Initialized {availableEntityTypes.Count} entity types:");
        foreach (var type in availableEntityTypes)
        {
            if (ManufacturingPartTypes.GetArrivalRates().TryGetValue(type.Name, out float rate))
            {
                Debug.Log($"  - {type.Name}: λ={rate:F2} parts/time unit, Priority: {type.Priority}");
            }
        }
        ManufacturingPartTypes.PrintConfiguration();
    }

    public List<EntityType> GetAvailableEntityTypes() => availableEntityTypes;

    public void InitializeModel()
    {
        InitializeEntityTypes();

        if (config.EnableVisualsAndLogs)
        {
            foreach (var visualizer in config.SceneNodeVisualizers)
            {
                if (visualizer == null || string.IsNullOrEmpty(visualizer.LogicalNodeId)) continue;

                this.nodeVisualizers[visualizer.LogicalNodeId] = visualizer;
            }
        }

        CreatePushSystemNodes();

        this.WorkerPool = new WorkerPool(config.TotalSharedWorkers, this);
        this.TrolleyPool = new TrolleyPool(config.TotalSharedTrolleys, this);
        this.workerHomeLocation = config.workerHomeLocation;

        if (_useRL)
        {
            LinkAgentsToNodes();
        }

        if (config.EnableVisualsAndLogs)
        {
            foreach (var visualizer in config.SceneNodeVisualizers)
            {
                if (visualizer == null || string.IsNullOrEmpty(visualizer.LogicalNodeId)) continue;

                if (nodes.TryGetValue(visualizer.LogicalNodeId, out BaseNode logicalNode))
                {
                    visualizer.Initialize(logicalNode);
                }
                else
                {
                    Debug.LogWarning($"Could not find logical node for visualizer with ID: {visualizer.LogicalNodeId}");
                }
            }
        }

        InitializeWorkerVisuals();

        if (config.IsBatchModeEnabled())
        {
            config.CreateBatchEntities(this);
        }

        foreach (var node in nodes.Values) { node.Start(); }

        foreach (var node in nodes.Values)
        {
            ScheduleEvent(new Event(0f, "INTERNAL_PROCESS_CHECK", null, node.NodeId));
        }
    }

    private void LinkAgentsToNodes()
    {
        if (!config.EnableRL)
            return;

        if (RLManager.Instance == null) return;

        var noAgentNodes = new HashSet<string> { "Start", "Sink", "WeldingStation_Machine" };

        Debug.Log($"[SimulationEngine LINKING] Starting link process for {nodes.Count} nodes.");

        foreach (var node in nodes.Values)
        {
            if (noAgentNodes.Contains(node.NodeId))
            {
                Debug.Log($"[SimulationEngine] Skipping agent linking for '{node.NodeId}' - node type doesn't require RL agent");
                continue;
            }

            Debug.Log($"[SimulationEngine] Attempting to link node: '{node.NodeId}'");

            MachineAgent agent = RLManager.Instance.GetAgentForNode(node.NodeId);
            if (agent != null)
            {
                Debug.Log($"---> SUCCESS: Agent found and linked to '{node.NodeId}'. Setting discipline to RL.");

                node.RLAgent = agent;
                agent.controlledNode = node;
                node.queueDiscipline = BaseNode.QueueDiscipline.RL;
            }
            else
            {
                Debug.Log($"---> INFO: No agent registered for node ID '{node.NodeId}'. This node will use the default discipline: {node.queueDiscipline}");
            }
        }

        Debug.Log($"[SimulationEngine LINKING] Linking process complete.");
    }

    private void InitializeWorkerVisuals()
    {
        if (!config.EnableVisualsAndLogs) return;
        foreach (Worker worker in WorkerPool.GetAllWorkers())
        {
            config.InstantiateWorkerVisual(worker, this);
        }
    }

    // Complete SimulationEngine.Run() method with ALL event types (both RL and non-RL)
    public IEnumerator Run()
    {
        SimLogger.Log(CurrentTime, $"[DEBUG] SimulationEngine.Run() started. Event queue size: {eventQueue.Count}");

        int eventCounter = 0;
        while (eventQueue.Count > 0 && !IsSimulationComplete())
        {
            SimLogger.Log(CurrentTime, $"[DEBUG] Processing event {eventCounter}, Queue size: {eventQueue.Count}, Current time: {CurrentTime}");

            Event currentEvent = GetNextEventFromQueue();
            if (currentEvent == null) break;

            SimLogger.Log(CurrentTime, $"[DEBUG] Got event: {currentEvent.EventType} scheduled for time {currentEvent.Time} at node {currentEvent.NodeId}");

            if (config.EnableVisualsAndLogs && currentEvent.Time > CurrentTime)
                yield return new WaitForSeconds(config.EventDelay);

            CurrentTime = currentEvent.Time;

            SimLogger.Log(CurrentTime, $"[DEBUG] Processing {currentEvent.EventType} event at time {CurrentTime} for entity #{currentEvent.EntityRef?.Id ?? -1} at node {currentEvent.NodeId}");

            if (nodes.TryGetValue(currentEvent.NodeId, out BaseNode targetNode))
            {
                switch (currentEvent.EventType)
                {
                    case "ARRIVAL":
                        SimLogger.Log(CurrentTime, $"EVENT: {currentEvent.EventType} at Node {targetNode.NodeId} for Entity #{currentEvent.EntityRef.Id}.");
                        targetNode.HandleArrival(currentEvent.EntityRef, CurrentTime);
                        break;

                    case "INTERNAL_PROCESS_CHECK":
                        if (targetNode != null) targetNode.TryStartProcessing(CurrentTime);
                        break;

                    case "ENTITY_GENERATION":
                        SimLogger.Log(CurrentTime, $"EVENT: {currentEvent.EventType} at Node {targetNode.NodeId} for Entity #{currentEvent.EntityRef.Id}.");
                        if (targetNode is SourceNode sn)
                            sn.HandleEntityGeneration(currentEvent.EntityRef, CurrentTime);
                        break;

                    case "LOAD_COMPLETE":
                        SimLogger.Log(CurrentTime, $"EVENT: {currentEvent.EventType} at Node {targetNode.NodeId} for Entity #{currentEvent.EntityRef.Id}.");
                        if (targetNode is LoadNode ln)
                            ln.HandleLoadComplete(currentEvent.EntityRef, CurrentTime, currentEvent.Details);
                        if (currentEvent.Details is TaskDetails details_load)
                            WorkerPool.ReleaseWorker(details_load.WorkerId);
                        break;

                    case "UNLOAD_COMPLETE":
                        SimLogger.Log(CurrentTime, $"EVENT: {currentEvent.EventType} at Node {targetNode.NodeId} for Entity #{currentEvent.EntityRef.Id}.");
                        if (targetNode is UnloadNode un)
                            un.HandleUnloadComplete(currentEvent.EntityRef, CurrentTime, currentEvent.Details);
                        if (currentEvent.Details is TaskDetails details_unload)
                            WorkerPool.ReleaseWorker(details_unload.WorkerId);
                        break;

                    case "PROCESS_COMPLETE":
                        SimLogger.Log(CurrentTime, $"EVENT: {currentEvent.EventType} at Node {targetNode.NodeId} for Entity #{currentEvent.EntityRef.Id}.");
                        if (targetNode is ProcessNode pn)
                            pn.HandleProcessComplete(currentEvent.EntityRef, CurrentTime, currentEvent.Details);
                        else if (targetNode is SplitNode split)
                            split.HandleProcessComplete(currentEvent.EntityRef, CurrentTime, currentEvent.Details);
                        else if (targetNode is MergeNode mn)
                            mn.HandleProcessComplete(currentEvent.EntityRef, CurrentTime, currentEvent.Details);
                        if (currentEvent.Details is TaskDetails details_pc) WorkerPool.ReleaseWorker(details_pc.WorkerId);
                        break;

                    case "TRANSPORT_COMPLETE":
                        SimLogger.Log(CurrentTime, $"EVENT: {currentEvent.EventType} at Node {targetNode.NodeId} for Entity #{currentEvent.EntityRef.Id}.");
                        if (targetNode is TransportNode tn)
                            tn.HandleTransportComplete(currentEvent.EntityRef, CurrentTime, currentEvent.Details);
                        if (currentEvent.Details is TaskDetails details_transport)
                            WorkerPool.ReleaseWorker(details_transport.WorkerId);
                        break;

                    // MISSING EVENTS THAT WERE CAUSING THE ISSUE:
                    case "SPLIT_COMPLETE":
                        SimLogger.Log(CurrentTime, $"EVENT: {currentEvent.EventType} at Node {targetNode.NodeId} for Entity #{currentEvent.EntityRef.Id}.");
                        if (targetNode is SplitNode splitNode)
                        {
                            splitNode.HandleProcessComplete(currentEvent.EntityRef, CurrentTime, currentEvent.Details);
                        }
                        if (currentEvent.Details is TaskDetails details_split)
                            WorkerPool.ReleaseWorker(details_split.WorkerId);
                        break;

                    case "MERGE_COMPLETE":
                        SimLogger.Log(CurrentTime, $"EVENT: {currentEvent.EventType} at Node {targetNode.NodeId} for Entity #{currentEvent.EntityRef.Id}.");
                        if (targetNode is MergeNode mergeNode)
                        {
                            mergeNode.HandleProcessComplete(currentEvent.EntityRef, CurrentTime, currentEvent.Details);
                        }
                        if (currentEvent.Details is TaskDetails details_merge)
                            WorkerPool.ReleaseWorker(details_merge.WorkerId);
                        break;

                    default:
                        SimLogger.Log(CurrentTime, $"[ERROR] Unhandled event type: {currentEvent.EventType} at node {currentEvent.NodeId}");
                        break;
                }
            }
            else
            {
                SimLogger.Log(CurrentTime, $"[ERROR] Could not find target node: {currentEvent.NodeId}");
            }

            if (config.EnableVisualsAndLogs)
            {
                yield return null;
            }
            else
            {
                eventCounter++;
                if (eventCounter > 1000)
                {
                    yield return null;
                    eventCounter = 0;
                }
            }

            eventCounter++;
        }

        SimLogger.Log(CurrentTime, $"[DEBUG] SimulationEngine.Run() ended. Final event count: {eventCounter}, Final time: {CurrentTime}, Queue empty: {eventQueue.Count == 0}, Sim complete: {IsSimulationComplete()}");
        IsDone = true;
    }

    // FIXED: Remove duplicate IsSimulationComplete method
    private bool IsSimulationComplete()
    {
        bool timeComplete = CurrentTime >= config.SimMaxTime;
        SimLogger.Log(CurrentTime, $"[DEBUG] IsSimulationComplete check: CurrentTime={CurrentTime}, SimMaxTime={config.SimMaxTime}, Complete={timeComplete}");
        return timeComplete;
    }

    public ReplicationStats GetResults()
    {
        var results = new ReplicationStats
        {
            NodeStatistics = new Dictionary<string, NodeStats>(),
            DetailedNodeStatistics = new Dictionary<string, DetailedNodeStats>(),
            CompletionStatsByType = new Dictionary<string, EntityCompletionStats>(),
            ThroughputByType = new Dictionary<string, float>(),
            AverageSojournTimeByType = new Dictionary<string, float>()
        };

        // Get overall system statistics from Sink
        if (nodes.TryGetValue("Sink", out BaseNode sinkNode) && sinkNode is SinkNode sink)
        {
            results.SystemThroughput = sink.TotalCompleted > 0 ? sink.TotalCompleted / CurrentTime : 0;
            results.AverageSojournTime = sink.sojournTimes.Any() ? sink.sojournTimes.Average() : 0;

            // NEW: Get per-type completion statistics from Sink
            results.CompletionStatsByType = sink.GetCompletionStatsByType();

            // NEW: Calculate per-type throughput and sojourn times
            foreach (var kvp in results.CompletionStatsByType)
            {
                string typeName = kvp.Key;
                var typeStats = kvp.Value;

                results.ThroughputByType[typeName] = typeStats.TotalCompleted / CurrentTime;
                results.AverageSojournTimeByType[typeName] = typeStats.AverageSojournTime;
            }
        }

        // Get node statistics (both overall and detailed)
        foreach (var node in nodes.Values)
        {
            if (node.NodeId != "Start" && node.NodeId != "Sink")
            {
                // Legacy overall stats for backward compatibility
                results.NodeStatistics[node.NodeId] = node.GetFinalStats(CurrentTime);

                // NEW: Detailed per-type stats
                results.DetailedNodeStatistics[node.NodeId] = node.GetDetailedFinalStats(CurrentTime);
            }
        }

        // ADD THIS NEW SECTION - Collect merge node statistics
        var mergeNodeStats = new Dictionary<string, MergeNodeStats>();
        foreach (var node in nodes.Values)
        {
            if (node is MergeNode mergeNode)
            {
                mergeNodeStats[node.NodeId] = mergeNode.GetMergeNodeStats(CurrentTime);
            }
        }
        results.MergeNodeStatistics = mergeNodeStats; // We need to add this field to ReplicationStats

        return results;
    }

    public int GetIdleWorkerCount() => WorkerPool.AvailableWorkers;
    public List<Task> GetPendingTasks() => _pendingTasks;

    public bool ProcessEventBatch()
    {
        SimLogger.Log(CurrentTime, $"[DEBUG] Entering ProcessEventBatch. Event queue size: {eventQueue.Count}, Pending requests: {RLManager.Instance?.pendingRequests ?? 0}");

        if (eventQueue.Count == 0)
        {
            SimLogger.Log(CurrentTime, "--- EVENT QUEUE EMPTY --- Simulation paused. Pending requests: " + (RLManager.Instance?.pendingRequests ?? 0));
            _consecutiveEmptyBatches++;
            if (_consecutiveEmptyBatches > 10) // Arbitrary threshold for stall detection
            {
                SimLogger.Log(CurrentTime, "[WARN] Potential stall detected: Queue empty for " + _consecutiveEmptyBatches + " consecutive calls. Check for stuck agent responses or deadlocks.");
            }
            return false;
        }

        _consecutiveEmptyBatches = 0;

        while (eventQueue.Count > 0)
        {
            // Check pendingRequests inside loop to abort if a request was made mid-batch
            if (RLManager.Instance != null && RLManager.Instance.pendingRequests > 0)
            {
                SimLogger.Log(CurrentTime, "[PAUSE MID-BATCH] Pending requests is " + RLManager.Instance.pendingRequests + ". Aborting batch processing to enforce global pause.");
                return false; // Abort the loop to freeze
            }

            Event currentEvent = GetNextEventFromQueue();
            if (currentEvent == null) continue;

            SimLogger.Log(currentEvent.Time, $"[DEBUG] Processing event: {currentEvent.EventType} for Entity #{currentEvent.EntityRef?.Id ?? -1} at Node {currentEvent.NodeId}. Current pending requests: {RLManager.Instance?.pendingRequests ?? 0}");

            CurrentTime = currentEvent.Time;

            if (nodes.TryGetValue(currentEvent.NodeId, out BaseNode targetNode))
            {
                switch (currentEvent.EventType)
                {
                    case "ARRIVAL":
                        targetNode.HandleArrival(currentEvent.EntityRef, CurrentTime);
                        break;

                    case "INTERNAL_PROCESS_CHECK":
                        targetNode.TryStartProcessing(CurrentTime);
                        break;

                    case "ENTITY_GENERATION":
                        if (targetNode is SourceNode sn)
                            sn.HandleEntityGeneration(currentEvent.EntityRef, CurrentTime);
                        break;

                    // --- START: ADDED MISSING EVENT HANDLERS ---

                    case "LOAD_COMPLETE":
                        if (targetNode is LoadNode ln)
                            ln.HandleLoadComplete(currentEvent.EntityRef, CurrentTime, currentEvent.Details);
                        break;

                    case "UNLOAD_COMPLETE":
                        if (targetNode is UnloadNode un)
                            un.HandleUnloadComplete(currentEvent.EntityRef, CurrentTime, currentEvent.Details);
                        break;

                    case "PROCESS_COMPLETE":
                        if (targetNode is ProcessNode pn)
                            pn.HandleProcessComplete(currentEvent.EntityRef, CurrentTime, currentEvent.Details);
                        else if (targetNode is SplitNode split)
                            split.HandleProcessComplete(currentEvent.EntityRef, CurrentTime, currentEvent.Details);
                        else if (targetNode is MergeNode mn)
                            mn.HandleProcessComplete(currentEvent.EntityRef, CurrentTime, currentEvent.Details);
                        break;

                    case "TRANSPORT_COMPLETE":
                        if (targetNode is TransportNode tn)
                            tn.HandleTransportComplete(currentEvent.EntityRef, CurrentTime, currentEvent.Details);
                        break;

                    // FIX: Add the missing case for SPLIT_COMPLETE
                    case "SPLIT_COMPLETE":
                        if (targetNode is SplitNode splitNode)
                        {
                            // This will call the HandleProcessComplete method in your SplitNode,
                            // which in turn calls HandleDeparture to perform the split.
                            splitNode.HandleProcessComplete(currentEvent.EntityRef, CurrentTime, currentEvent.Details);
                        }
                        break;
                    case "MERGE_COMPLETE":
                        SimLogger.Log(CurrentTime, $"EVENT: {currentEvent.EventType} at Node {targetNode.NodeId} for Entity #{currentEvent.EntityRef.Id}.");
                        if (targetNode is MergeNode mergeNode)
                        {
                            mergeNode.HandleProcessComplete(currentEvent.EntityRef, CurrentTime, currentEvent.Details);
                            // The HandleProcessComplete will call HandleDeparture which routes to WeldingStation_Unload
                        }
                        else
                        {
                            SimLogger.Log(CurrentTime, $"[ERROR] MERGE_COMPLETE event received at non-merge node: {targetNode.NodeId}");
                        }
                        // Release worker if task details provided
                        if (currentEvent.Details is TaskDetails details_merge)
                            WorkerPool.ReleaseWorker(details_merge.WorkerId);
                        break;

                    default:
                        SimLogger.Log(CurrentTime, $"[ERROR] Unhandled event type: {currentEvent.EventType} at node {currentEvent.NodeId}");
                        break;
                }

                if (IsSimulationComplete())
                {
                    SimLogger.Log(CurrentTime, "[DEBUG] Simulation complete detected in ProcessEventBatch.");
                    IsDone = true;
                    return false;
                }
            }
        }

        SimLogger.Log(CurrentTime, $"[DEBUG] Exiting ProcessEventBatch. Queue now: {eventQueue.Count}, Pending requests: {RLManager.Instance?.pendingRequests ?? 0}");

        return eventQueue.Count > 0;
    }

    public float ExecuteRLAction(Task taskToExecute)
    {
        List<Worker> idleWorkers = WorkerPool.GetIdleWorkers();
        if (idleWorkers.Count > 0 && taskToExecute != null && _pendingTasks.Contains(taskToExecute))
        {
            _pendingTasks.Remove(taskToExecute);
            Worker worker = idleWorkers[0];
            worker.AssignTask(taskToExecute, CurrentTime);
            taskToExecute.LocationNode.OnWorkerAssigned(taskToExecute.TargetEntity, worker, CurrentTime);
            return 0.01f;
        }
        return -0.01f;
    }

    void CreatePushSystemNodes()
    {
        var visualizerData = config.SceneNodeVisualizers.ToDictionary(v => v.LogicalNodeId);
        float GetTime(string nodeId)
        {
            return visualizerData.TryGetValue(nodeId, out var viz) && viz.ProcessingTime > 0 ? viz.ProcessingTime : 1f;
        }

        var sourceNode = new SourceNode { NodeId = "Start" };
        sourceNode.MachineType = MachineType.Source;
        sourceNode.Initialize(this); AddNode(sourceNode);

        // Configure source node based on Inspector settings
        if (config.IsBatchModeEnabled())
        {
            sourceNode.DisableArrivals();
            Debug.Log("SourceNode: Exponential arrivals disabled - batch mode active");
        }
        else if (config.IsExponentialArrivalsEnabled())
        {
            // Exponential arrivals are enabled by default, no action needed
            Debug.Log("SourceNode: Exponential arrivals enabled");
        }

        AddNode(sourceNode);

        var lcLoad = new LoadNode { NodeId = "LC_Load" };
        lcLoad.MachineType = MachineType.OneToOne;
        lcLoad.LoadingTimeSampler = Samplers.ExponentialSampler(1.0f / GetTime(lcLoad.NodeId));
        lcLoad.Initialize(this); AddNode(lcLoad);

        var laserCutting = new SplitNode { NodeId = "LaserCutting_Machine" };
        laserCutting.MachineType = MachineType.OneToMany;
        laserCutting.ProcessingTimeSampler = Samplers.ExponentialSampler(1.0f / GetTime(laserCutting.NodeId));
        laserCutting.Initialize(this); AddNode(laserCutting);

        var lcUnload = new UnloadNode { NodeId = "LC_Unload" };
        lcUnload.MachineType = MachineType.OneToOne;
        lcUnload.UnloadingTimeSampler = Samplers.ExponentialSampler(1.0f / GetTime(lcUnload.NodeId));
        lcUnload.Initialize(this); AddNode(lcUnload);

        var transport = new TransportNode { NodeId = "Transport_LC" };
        transport.MachineType = MachineType.OneToOne;
        transport.TravelTimeSampler = Samplers.ExponentialSampler(1.0f / GetTime(transport.NodeId));
        transport.Initialize(this); AddNode(transport);

        var ppLoad = new LoadNode { NodeId = "PP_Load" };
        ppLoad.MachineType = MachineType.OneToOne;
        ppLoad.LoadingTimeSampler = Samplers.ExponentialSampler(1.0f / GetTime(ppLoad.NodeId));
        ppLoad.Initialize(this); AddNode(ppLoad);

        var powerPress = new ProcessNode { NodeId = "PowerPress_Machine" };
        powerPress.MachineType = MachineType.OneToOne;
        powerPress.ProcessingTimeSampler = Samplers.ExponentialSampler(1.0f / GetTime(powerPress.NodeId));
        powerPress.Initialize(this); AddNode(powerPress);

        var ppUnload = new UnloadNode { NodeId = "PP_Unload" };
        ppUnload.MachineType = MachineType.OneToOne;
        ppUnload.UnloadingTimeSampler = Samplers.ExponentialSampler(1.0f / GetTime(ppUnload.NodeId));
        ppUnload.Initialize(this); AddNode(ppUnload);

        var transportPPToCNC = new TransportNode { NodeId = "Transport_PP_to_CNC" };
        transportPPToCNC.MachineType = MachineType.OneToOne;
        transportPPToCNC.TravelTimeSampler = Samplers.ExponentialSampler(1.0f / GetTime(transportPPToCNC.NodeId));
        transportPPToCNC.Initialize(this);
        AddNode(transportPPToCNC);

        var cncLoad = new LoadNode { NodeId = "CNC_Load" };
        cncLoad.MachineType = MachineType.OneToOne;
        cncLoad.LoadingTimeSampler = Samplers.ExponentialSampler(1.0f / GetTime(cncLoad.NodeId));
        cncLoad.Initialize(this); AddNode(cncLoad);

        var cncBending = new ProcessNode { NodeId = "CNCBending_Machine" };
        cncBending.MachineType = MachineType.OneToOne;
        cncBending.ProcessingTimeSampler = Samplers.ExponentialSampler(1.0f / GetTime(cncBending.NodeId));
        cncBending.Initialize(this); AddNode(cncBending);

        var cncUnload = new UnloadNode { NodeId = "CNC_Unload" };
        cncUnload.MachineType = MachineType.OneToOne;
        cncUnload.UnloadingTimeSampler = Samplers.ExponentialSampler(1.0f / GetTime(cncUnload.NodeId));
        cncUnload.Initialize(this); AddNode(cncUnload);

        var weldingLoad = new LoadNode { NodeId = "WeldingStation_Load" };
        weldingLoad.MachineType = MachineType.OneToOne;
        weldingLoad.LoadingTimeSampler = Samplers.ExponentialSampler(1.0f / GetTime(weldingLoad.NodeId));
        weldingLoad.Initialize(this); AddNode(weldingLoad);

        var weldingStation = new MergeNode { NodeId = "WeldingStation_Machine" };
        weldingStation.MachineType = MachineType.ManyToOne;
        weldingStation.ProcessingTimeSampler = Samplers.ExponentialSampler(1.0f / GetTime(weldingStation.NodeId));
        weldingStation.RequiredPartTypes = new List<string> { "LeftComponent", "RightComponent", "MediumPart", "ComplexPart" };
        weldingStation.RequiredQuantities = new List<int> { 1, 1, 1, 1 };
        weldingStation.OutputPartType = "FinalProduct";
        weldingStation.Initialize(this); AddNode(weldingStation);

        var weldingUnload = new UnloadNode { NodeId = "WeldingStation_Unload" };
        weldingUnload.MachineType = MachineType.OneToOne;
        weldingUnload.UnloadingTimeSampler = Samplers.ExponentialSampler(1.0f / GetTime(weldingUnload.NodeId));
        weldingUnload.Initialize(this); AddNode(weldingUnload);

        var sinkNode = new SinkNode { NodeId = "Sink", SourceNodeId = "Start" };
        sinkNode.MachineType = MachineType.Sink;
        sinkNode.Initialize(this); AddNode(sinkNode);
    }

    // FIXED: Remove duplicate ScheduleEvent method, keep only this one with debug logging
    public void ScheduleEvent(Event newEvent)
    {
        if (newEvent.Time < this.CurrentTime) newEvent.Time = this.CurrentTime;
        int i = 0;
        while (i < eventQueue.Count && eventQueue[i].CompareTo(newEvent) <= 0) i++;
        eventQueue.Insert(i, newEvent);

        SimLogger.Log(CurrentTime, $"[DEBUG] Event scheduled: {newEvent.EventType} at time {newEvent.Time} for entity #{newEvent.EntityRef?.Id ?? -1} at node {newEvent.NodeId}. Queue size now: {eventQueue.Count}");
    }

    private Event GetNextEventFromQueue()
    {
        if (eventQueue.Count == 0) return null;
        Event nextEvent = eventQueue[0];
        eventQueue.RemoveAt(0);
        return nextEvent;
    }

    public void AddNode(BaseNode node)
    {
        node.queueDiscipline = config.NodeQueueDiscipline;
        nodes[node.NodeId] = node;
    }
    public BaseNode GetNodeById(string nodeId) => nodes.TryGetValue(nodeId, out var node) ? node : null;
    public NodeVisualizer GetNodeVisualizer(string nodeId) => nodeVisualizers.TryGetValue(nodeId, out var viz) ? viz : null;
    public void RequestTask(Task task)
    {
        _pendingTasks.Add(task);
        SimLogger.Log(CurrentTime, $"[SimulationEngine] New task '{task.Type}' for Entity #{task.TargetEntity.Id} received. Pending tasks: {_pendingTasks.Count}");

        AssignAvailableTasks();
    }
    public void AssignAvailableTasks()
    {
        SimLogger.Log(CurrentTime, $"[ASSIGN_TASKS] Starting assignment. Pending tasks: {_pendingTasks.Count}, Idle workers: {WorkerPool.AvailableWorkers}");

        SimLogger.Log(CurrentTime, $"[WORKER_SHORTAGE] All workers busy with {_pendingTasks.Count} tasks waiting!");
        LogAllWorkerStatus();


        if (WorkerPool == null) { Debug.LogError("WorkerPool is NULL!"); return; }
        Debug.Log($"[Dispatcher] Checking for assignments... Pending Tasks: {_pendingTasks.Count}, Idle Workers: {WorkerPool.AvailableWorkers}");

        List<Worker> idleWorkers = WorkerPool.GetIdleWorkers();

        if (_schedulingPolicy == SchedulingPolicy.ShortestProcessingTime)
        {
            _pendingTasks.Sort((a, b) => a.Duration.CompareTo(b.Duration));
        }

        while (_pendingTasks.Count > 0 && idleWorkers.Count > 0)
        {
            Worker worker = idleWorkers[0];
            idleWorkers.RemoveAt(0);
            Task assignedTask = _pendingTasks[0];
            _pendingTasks.RemoveAt(0);
            worker.AssignTask(assignedTask, CurrentTime);
            assignedTask.LocationNode.OnWorkerAssigned(assignedTask.TargetEntity, worker, CurrentTime);
            SimLogger.Log(CurrentTime, $"DISPATCHER: Assigned Worker #{worker.Id} to Task at Node {assignedTask.LocationNode.NodeId} for Entity #{assignedTask.TargetEntity.Id}.");
        }
    }

    // === ADD THIS METHOD TO YOUR SIMULATIONENGINE CLASS ===
    public void LogAllWorkerStatus()
    {
        SimLogger.Log(CurrentTime, "========== WORKER STATUS REPORT ==========");
        SimLogger.Log(CurrentTime, $"Total Workers: {WorkerPool.GetAllWorkers().Count}, Available: {WorkerPool.AvailableWorkers}");

        var allWorkers = WorkerPool.GetAllWorkers();
        for (int i = 0; i < allWorkers.Count; i++)
        {
            var worker = allWorkers[i];
            string status = worker.IsIdle ? "IDLE" : "BUSY";
            string taskInfo = "None";
            string locationInfo = "Home";

            if (!worker.IsIdle && worker.CurrentTask != null)
            {
                taskInfo = $"{worker.CurrentTask.Type} for Entity #{worker.CurrentTask.TargetEntity.Id}";
                locationInfo = worker.CurrentTask.LocationNode.NodeId;
            }

            SimLogger.Log(CurrentTime, $"Worker #{worker.Id}: {status} | Task: {taskInfo} | Location: {locationInfo}");
        }
        SimLogger.Log(CurrentTime, "=========================================");
    }
    public Vector3? GetNodePosition(string nodeId) => GetNodeVisualizer(nodeId)?.transform.position;
    public void InstantiateEntityVisual(Entity entity) => config.InstantiateEntityVisual(entity, this);
    public void DestroyEntityVisual(int entityId) => config.DestroyEntityVisual(entityId);
    public bool TryGetNodeVisualizer(string nodeId, out NodeVisualizer visualizer) => nodeVisualizers.TryGetValue(nodeId, out visualizer);
    public int GetCompletedCount() => (nodes.TryGetValue("Sink", out BaseNode sinkNode) && sinkNode is SinkNode sink) ? sink.TotalCompleted : 0;
    public int GetTotalQueueLength() => nodes.Values.Sum(node => node.CurrentQueueSize);

    public void LogAnimationEvent(string eventName, int? entityId = null, string nodeId = null, string toNodeId = null)
    {
        if (config.EnableVisualsAndLogs)
        {
            string logMessage = $"[Time: {CurrentTime:F2}] {eventName} | Entity: {entityId?.ToString() ?? "N/A"} | Node: {nodeId ?? "N/A"}";
            if (!string.IsNullOrEmpty(toNodeId)) { logMessage += $" -> {toNodeId}"; }
        }
    }

    public bool IsDeadlocked()
    {
        bool noFutureEvents = eventQueue.Count == 0;
        bool noPendingWork = _pendingTasks.Count == 0;

        if (!IsDone && noFutureEvents && noPendingWork)
        {
            Debug.LogError("DEADLOCK DETECTED! The simulation is stuck. Check the state of all nodes and entities.");
            Debug.Break();
            return true;
        }
        return false;
    }

    public void Reset()
    {
        Debug.Log("--- SIMULATION ENGINE RESET ---");
        CurrentTime = 0;
        eventQueue.Clear();
        _pendingTasks.Clear();

        foreach (var node in nodes.Values)
        {
            node.Reset();
        }

        if (config.IsBatchModeEnabled())
        {
            config.CreateBatchEntities(this);
        }
    }
}