// In Assets/Scripts/NodeVisualizer.cs
using UnityEngine;
using TMPro;
using System.Linq;
using System.Collections.Generic; // Needed for List

public class NodeVisualizer : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private TextMeshProUGUI nodeIdText;
    [SerializeField] private TextMeshProUGUI queueInfoText;
    public float ProcessingTime = -1.0f;

    [Header("Visual Entity Layout")]
    [Tooltip("Vertical spacing between entities in a single queue.")]
    public float EntitySpacing = 10.0f;
    [Tooltip("Horizontal spacing between the queues of different entity types.")]
    public float PerTypeQueueSpacing = 8.0f;
    [Tooltip("Where the service spot is relative to the node center.")]
    public Vector3 ServicePosition = new Vector3(0f, 1.5f, 0f);
    [Tooltip("Where the first entity in a queue appears, relative to the node center.")]
    public Vector3 QueueStartPosition = new Vector3(0f, -3.0f, 0f);
    [Tooltip("The direction the queue grows (e.g., (0, -1, 0) for down).")]
    public Vector3 QueueDirection = new Vector3(0f, -1f, 0f);

    [Header("Merge Queue Layout (for Merge Nodes)")]
    public Vector3 MergeQueueStartPosition = new Vector3(3f, -1f, 0f);
    public Vector3 MergeQueueDirection = new Vector3(1f, 0f, 0f);

    public string LogicalNodeId;
    private BaseNode _simNodeLogic;
    private SimulationEngine _simulator;
    private bool _isInitialized = false;

    // Cache previous values for efficiency
    private int _lastQueueCount = -1;
    private int _lastInServiceCount = -1;

    public void Initialize(BaseNode logicNode)
    {
        this._simNodeLogic = logicNode;
        this._simulator = logicNode.simulator;
        this.LogicalNodeId = logicNode.NodeId;
        if (nodeIdText != null)
        {
            nodeIdText.text = this.LogicalNodeId;
        }
        _isInitialized = true;
        UpdateVisuals();
    }

    void Update()
    {
        if (_isInitialized)
        {
            CheckAndUpdateIfChanged();
        }
    }

    private void CheckAndUpdateIfChanged()
    {
        if (_simNodeLogic == null) return;

        int queueCount = _simNodeLogic.GetQueueCount();
        int inServiceCount = _simNodeLogic.GetNumInService();

        if (queueCount != _lastQueueCount || inServiceCount != _lastInServiceCount)
        {
            UpdateUIDisplay(queueCount, inServiceCount, _simNodeLogic.ServerCapacity);
        }
    }

    public void UpdateUIDisplay(int queueCount, int inServiceCount, int capacity)
    {
        if (queueInfoText != null)
        {
            queueInfoText.text = $"Q: {queueCount} | S: {inServiceCount}/{capacity}";
        }
        _lastQueueCount = queueCount;
        _lastInServiceCount = inServiceCount;
    }

    public void UpdateVisuals()
    {
        if (!_isInitialized || _simNodeLogic == null) return;
        CheckAndUpdateIfChanged();
    }

    // NEW METHOD for per-type queue positioning
    public Vector3 GetPositionForEntity(Entity entity, int positionInTypeQueue, int typeIndex, int totalTypes)
    {
        Vector3 nodeCenter = transform.position;

        // Calculate the horizontal offset for this entity's type queue
        float totalLayoutWidth = PerTypeQueueSpacing * (totalTypes - 1);
        float startX = -totalLayoutWidth / 2.0f;
        Vector3 typeColumnOffset = new Vector3(startX + (typeIndex * PerTypeQueueSpacing), 0, 0);

        // If entity is being served (position < 0)
        if (positionInTypeQueue < 0)
        {
            return nodeCenter + ServicePosition + typeColumnOffset;
        }

        // If entity is in a queue
        Vector3 positionInColumn = QueueDirection.normalized * EntitySpacing * positionInTypeQueue;
        return nodeCenter + QueueStartPosition + typeColumnOffset + positionInColumn;
    }

    // The old method is now deprecated but kept to prevent compile errors
    // before BaseNode is updated.
    [System.Obsolete("Use GetPositionForEntity(Entity, int, int, int) instead.")]
    public Vector3 GetPositionForEntity(int queuePosition)
    {
        Vector3 nodeCenter = transform.position;
        if (queuePosition < 0) return nodeCenter + ServicePosition;
        Vector3 queueOffset = QueueStartPosition + (QueueDirection.normalized * EntitySpacing * queuePosition);
        return nodeCenter + queueOffset;
    }

    void OnDrawGizmos()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(transform.position, Vector3.one * 0.6f);

        // Get total types - works in both edit mode and play mode
        int totalTypes;
        if (Application.isPlaying && _simulator != null)
        {
            totalTypes = _simulator.GetAvailableEntityTypes().Count;
        }
        else
        {
            // Fallback for edit mode - use the static method
            totalTypes = ManufacturingPartTypes.GetTotalPartTypeCount();
        }

        float totalLayoutWidth = PerTypeQueueSpacing * (totalTypes - 1);
        float startX = -totalLayoutWidth / 2.0f;

        // Draw regular queue gizmos
        for (int typeIndex = 0; typeIndex < totalTypes; typeIndex++)
        {
            Vector3 typeColumnOffset = new Vector3(startX + (typeIndex * PerTypeQueueSpacing), 0, 0);

            // Draw service position for this type
            Gizmos.color = Color.green;
            Vector3 servicePos = transform.position + ServicePosition + typeColumnOffset;
            Gizmos.DrawWireSphere(servicePos, 0.4f);

            // Draw queue positions for this type
            Gizmos.color = Color.yellow;
            Vector3 queueStartPos = transform.position + QueueStartPosition + typeColumnOffset;
            for (int i = 0; i < 4; i++)
            {
                Vector3 queuePos = queueStartPos + (QueueDirection.normalized * EntitySpacing * i);
                Gizmos.DrawWireCube(queuePos, Vector3.one * 0.3f);
                if (i > 0)
                {
                    Vector3 prevPos = queueStartPos + (QueueDirection.normalized * EntitySpacing * (i - 1));
                    Gizmos.DrawLine(prevPos, queuePos);
                }
            }
        }

        // ENHANCED: Draw merge queue gizmos for MergeNodes
        // Check if this is a merge node - works in both edit mode and play mode
        bool isMergeNode = false;
        if (Application.isPlaying && _simNodeLogic != null)
        {
            isMergeNode = _simNodeLogic.MachineType == MachineType.ManyToOne;
        }
        else
        {
            // In edit mode, be more specific about merge node detection
            // Only show merge queue for the actual processing node, not load/unload
            string nodeName = gameObject.name.ToLower();
            isMergeNode = (nodeName.Contains("weld") && !nodeName.Contains("load") && !nodeName.Contains("unload")) ||
                         (nodeName.Contains("merge") && !nodeName.Contains("load") && !nodeName.Contains("unload")) ||
                         (nodeName.Contains("assembly") && !nodeName.Contains("load") && !nodeName.Contains("unload"));
        }

        if (isMergeNode)
        {
            // Calculate where the regular queues end to position merge queue properly
            float lastQueueX = totalLayoutWidth / 2.0f; // Position of the rightmost regular queue
            float mergeQueueXOffset = lastQueueX + PerTypeQueueSpacing + 1.5f; // Add extra spacing

            Gizmos.color = Color.magenta;

            // Position merge queue to the right of the last regular queue
            Vector3 mergeStart = transform.position + new Vector3(mergeQueueXOffset, -1f, 0f);
            Gizmos.DrawWireCube(mergeStart, Vector3.one * 0.5f);

            // Draw merge queue positions extending horizontally to the right
            for (int i = 0; i < 6; i++)
            {
                Vector3 mergePos = mergeStart + new Vector3(EntitySpacing * 0.8f * i, 0f, 0f);
                Gizmos.DrawWireCube(mergePos, Vector3.one * 0.4f);

                if (i > 0)
                {
                    Vector3 prevPos = mergeStart + new Vector3(EntitySpacing * 0.8f * (i - 1), 0f, 0f);
                    Gizmos.DrawLine(prevPos, mergePos);
                }
            }

            // Add a label area for the merge queue
            Gizmos.color = Color.red;
            Vector3 labelPos = mergeStart + new Vector3(0f, 0.8f, 0f);
            Gizmos.DrawWireSphere(labelPos, 0.25f);

            // Draw a connection line from the node center to merge queue
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(transform.position + new Vector3(0.5f, 0f, 0f), mergeStart);
        }
    }

    /// <summary>
    /// Gets the position for an entity in the special "Merge Queue".
    /// </summary>
    public Vector3 GetPositionForMergeQueueEntity(int positionInMergeQueue)
    {
        Vector3 nodeCenter = transform.position;

        // Calculate where the regular queues end to position merge queue properly
        int totalTypes = Application.isPlaying ? _simulator.GetAvailableEntityTypes().Count : ManufacturingPartTypes.GetTotalPartTypeCount();
        float totalLayoutWidth = PerTypeQueueSpacing * (totalTypes - 1);
        float lastQueueX = totalLayoutWidth / 2.0f; // Position of the rightmost regular queue
        float mergeQueueXOffset = lastQueueX + PerTypeQueueSpacing + 1.5f; // Add extra spacing

        // Position entities horizontally in the merge queue
        Vector3 mergeStart = new Vector3(mergeQueueXOffset, -1f, 0f);
        Vector3 offset = new Vector3(EntitySpacing * 0.8f * positionInMergeQueue, 0f, 0f);

        return nodeCenter + mergeStart + offset;
    }
}