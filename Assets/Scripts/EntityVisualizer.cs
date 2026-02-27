// Assets/Scripts/EntityVisualizer.cs
using UnityEngine;
using TMPro;

public class EntityVisualizer : MonoBehaviour
{
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private TextMeshPro entityIdText;

    // Logical data
    public Entity LogicalEntity { get; private set; }
    private SimulationEngine _simulationEngine;

    // Visual targets
    private Vector3 _targetPosition;
    private Color _targetColor;
    private Color _entityTypeColor;

    // A tiny random jitter so visuals don’t overlap perfectly
    private Vector3 _positionOffset;

    private bool _isInitialized = false;

    public void Initialize(Entity logicalEntity, SimulationEngine sim)
    {
        LogicalEntity = logicalEntity;
        _simulationEngine = sim;

        // pick up the entity‐type color/name
        if (logicalEntity.Type != null)
        {
            _entityTypeColor = logicalEntity.Type.VisualColor;
            if (entityIdText != null)
            {
                entityIdText.text = $"{logicalEntity.Type.Name}\n#{logicalEntity.Id}";
                entityIdText.color = Color.white;
            }
            if (spriteRenderer != null)
                spriteRenderer.color = _entityTypeColor;
        }
        else
        {
            _entityTypeColor = Color.white;
            if (entityIdText != null)
                entityIdText.text = logicalEntity.Id.ToString();
            Debug.LogWarning($"EntityVisualizer: Entity {logicalEntity.Id} has null Type!");
        }

        // generate a small random offset once
        _positionOffset = new Vector3(
            Random.Range(-0.5f, 0.5f),
            Random.Range(-0.5f, 0.5f),
            0f
        );

        // place at the Start node (plus offset)
        Vector3 basePos = sim.GetNodePosition("Start") ?? Vector3.zero;
        transform.position = basePos + _positionOffset;
        _targetPosition = transform.position;
        _targetColor = _entityTypeColor;

        _isInitialized = true;
    }

    public void SetTarget(Vector3 position, Color color)
    {
        // mix base color with “in-transit” color
        _targetColor = Color.Lerp(_entityTypeColor, color, 0.5f);
        // apply the *same* offset so each entity fans out around the node
        _targetPosition = position + _positionOffset;
    }

    void Update()
    {
        if (!_isInitialized) return;

        // instant teleport every frame
        transform.position = _targetPosition;

        if (spriteRenderer != null)
            spriteRenderer.color = _targetColor;
    }

    // Force‐move helper left unchanged
    [ContextMenu("Force Move to Target")]
    public void ForceInstantMove()
    {
        if (!_isInitialized) return;
        transform.position = _targetPosition;
        if (spriteRenderer != null) spriteRenderer.color = _targetColor;
        Debug.Log($"EntityVisualizer {LogicalEntity.Id}: Force-moved to {_targetPosition}");
    }
}
