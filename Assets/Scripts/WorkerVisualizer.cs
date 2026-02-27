// In Assets/Scripts/WorkerVisualizer.cs
using UnityEngine;
using TMPro;

public class WorkerVisualizer : MonoBehaviour
{
    [SerializeField] private TextMeshPro workerIdText;

    public Worker LogicalWorker { get; private set; }
    private SimulationEngine _simulator;
    private Vector3 _targetPosition;
    private bool _isInitialized = false;

    // Debug variables to track state changes
    private bool _wasIdleLastFrame = false;
    private string _lastTaskNodeId = "";

    public void Initialize(Worker logicalWorker, SimulationEngine sim)
    {
        this.LogicalWorker = logicalWorker;
        this._simulator = sim;
        this.name = $"WorkerVisual_{LogicalWorker.Id}";

        if (workerIdText != null)
            workerIdText.text = LogicalWorker.Id.ToString();

        // Set initial target to home location
        if (_simulator.workerHomeLocation != null)
        {
            _targetPosition = _simulator.workerHomeLocation.position;
            Debug.Log($"Worker {LogicalWorker.Id} - Home location set to: ({_simulator.workerHomeLocation.position.x:F2}, {_simulator.workerHomeLocation.position.y:F2}, {_simulator.workerHomeLocation.position.z:F2})");
        }
        else
        {
            _targetPosition = this.transform.position;
            Debug.LogError($"Worker {LogicalWorker.Id} - NO HOME LOCATION SET! Using current position as fallback.");
        }

        _isInitialized = true;
        _wasIdleLastFrame = LogicalWorker.IsIdle;

        Debug.Log($"--- Worker {LogicalWorker.Id} Initialized --- Actual position: ({this.transform.position.x:F2}, {this.transform.position.y:F2}, {this.transform.position.z:F2}), Initial IsIdle: {LogicalWorker.IsIdle}");
    }

    void Update()
    {
        if (!_isInitialized || _simulator == null || LogicalWorker == null) return;

        // Debug state changes
        bool currentlyIdle = LogicalWorker.IsIdle;
        string currentTaskNodeId = LogicalWorker.CurrentTask?.LocationNode?.NodeId ?? "None";

        if (currentlyIdle != _wasIdleLastFrame)
        {
            Debug.Log($"Worker {LogicalWorker.Id} - State changed: IsIdle = {currentlyIdle}, CurrentTask = {(LogicalWorker.CurrentTask != null ? "Assigned" : "None")}");
            _wasIdleLastFrame = currentlyIdle;
        }

        if (currentTaskNodeId != _lastTaskNodeId)
        {
            Debug.Log($"Worker {LogicalWorker.Id} - Task location changed from '{_lastTaskNodeId}' to '{currentTaskNodeId}'");
            _lastTaskNodeId = currentTaskNodeId;
        }

        Vector3 oldTargetPosition = _targetPosition;

        // Determine the target position based on the worker's state
        if (LogicalWorker.IsIdle || LogicalWorker.CurrentTask == null)
        {
            // Worker is idle, should be at home location
            if (_simulator.workerHomeLocation != null)
            {
                _targetPosition = _simulator.workerHomeLocation.position;
            }
            else
            {
                Debug.LogError($"Worker {LogicalWorker.Id} - Worker Home Location is NULL!");
            }
        }
        else
        {
            // Worker is busy, go to the node where the task is located
            string targetNodeId = LogicalWorker.CurrentTask.LocationNode.NodeId;
            if (_simulator.TryGetNodeVisualizer(targetNodeId, out NodeVisualizer nodeViz) && nodeViz != null)
            {
                // Place the worker icon slightly above the node it's working at
                _targetPosition = nodeViz.transform.position + new Vector3(0, 30, 0);
            }
            else
            {
                Debug.LogWarning($"Worker {LogicalWorker.Id} - Could not find visualizer for node '{targetNodeId}'");
            }
        }

        // Log target position changes
        if (Vector3.Distance(oldTargetPosition, _targetPosition) > 0.1f)
        {
            Debug.Log($"Worker {LogicalWorker.Id} - Target position changed to: ({_targetPosition.x:F2}, {_targetPosition.y:F2}, {_targetPosition.z:F2}), IsIdle: {LogicalWorker.IsIdle}");
        }

        // Smoothly move towards the current target position every frame
        transform.position = Vector3.Lerp(transform.position, _targetPosition, Time.deltaTime * 10f);
    }

    // Add this method to manually check worker state from inspector or other scripts
    [ContextMenu("Debug Worker State")]
    public void DebugWorkerState()
    {
        if (LogicalWorker == null)
        {
            Debug.Log($"Worker Visual {name} - LogicalWorker is NULL");
            return;
        }

        //Debug.Log($"=== Worker {LogicalWorker.Id} Debug ===");
        //Debug.Log($"IsIdle: {LogicalWorker.IsIdle}");
        //Debug.Log($"CurrentTask: {(LogicalWorker.CurrentTask != null ? LogicalWorker.CurrentTask.TaskType.ToString() : "None")}");
        //Debug.Log($"Current Position: ({transform.position.x:F2}, {transform.position.y:F2}, {transform.position.z:F2})");
        //Debug.Log($"Target Position: ({_targetPosition.x:F2}, {_targetPosition.y:F2}, {_targetPosition.z:F2})");

        if (_simulator.workerHomeLocation != null)
        {
            //Debug.Log($"Home Location: ({_simulator.workerHomeLocation.position.x:F2}, {_simulator.workerHomeLocation.position.y:F2}, {_simulator.workerHomeLocation.position.z:F2})");
        }
        else
        {
            //Debug.Log("Home Location: NULL!");
        }
    }

    /// <summary>
    /// Immediately teleport the visual to a new world?space position.
    /// </summary>
    public void SetTarget(Vector3 targetPosition)
    {
        // update our internal target so the Update() Lerp will also track this
        _targetPosition = targetPosition;
        // snap the transform immediately
        transform.position = targetPosition;
    }

}