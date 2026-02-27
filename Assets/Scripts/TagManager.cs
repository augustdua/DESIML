using System.Collections.Generic;

/// <summary>
/// Manages the creation, assignment, and return of CONWIP tags (licenses)
/// to control the work-in-progress (WIP) level of the system.
/// </summary>
public class TagManager
{
    private Queue<int> availableTags;
    private Dictionary<int, int> tagToEntityMap; // key: tagId, value: entityId
    private Dictionary<int, int> entityToTagMap; // key: entityId, value: tagId
    private int totalTags;

    public TagManager(int tagCount)
    {
        totalTags = tagCount;
        availableTags = new Queue<int>();
        tagToEntityMap = new Dictionary<int, int>();
        entityToTagMap = new Dictionary<int, int>();

        // Initialize the queue with all available tag IDs (e.g., 0, 1, 2...)
        for (int i = 0; i < tagCount; i++)
        {
            availableTags.Enqueue(i);
        }
    }

    public bool HasAvailableTag => availableTags.Count > 0;
    public int AvailableTags => availableTags.Count;
    public int TagsInUse => totalTags - availableTags.Count;

    /// <summary>
    /// Gets an available tag and assigns it to an entity.
    /// </summary>
    /// <returns>The tag ID, or -1 if none are available.</returns>
    public int GetTag(int entityId)
    {
        if (!HasAvailableTag)
        {
            return -1; // No tags available
        }

        int tagId = availableTags.Dequeue();
        tagToEntityMap[tagId] = entityId;
        entityToTagMap[entityId] = tagId;
        return tagId;
    }

    /// <summary>
    /// Returns a tag to the available pool.
    /// </summary>
    public void ReturnTag(int tagId, int entityId)
    {
        // Ensure the tag is being returned by the correct entity before accepting it
        if (tagToEntityMap.ContainsKey(tagId) && tagToEntityMap[tagId] == entityId)
        {
            tagToEntityMap.Remove(tagId);
            entityToTagMap.Remove(entityId);
            availableTags.Enqueue(tagId);
        }
    }

    /// <summary>
    /// Looks up the tag ID currently assigned to a given entity.
    /// </summary>
    /// <returns>The tag ID, or -1 if the entity has no tag.</returns>
    public int GetTagForEntity(int entityId)
    {
        return entityToTagMap.ContainsKey(entityId) ? entityToTagMap[entityId] : -1;
    }

    /// <summary>
    /// Provides a simple string summary of the tag status.
    /// </summary>
    public string GetStatusString()
    {
        return $"Tags: {AvailableTags}/{totalTags} available, {TagsInUse} in use";
    }
}