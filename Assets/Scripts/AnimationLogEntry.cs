// In Scripts/AnimationLogEntry.cs
using System.Collections.Generic;

[System.Serializable] // Allows Unity to serialize this if you inspect it
public class AnimationLogEntry
{
    public float time;
    public string @event; // Use @ to use 'event' as a variable name
    public int? entity_id;
    public string entity_class;
    public string node_id;
    public string to_node_id;
    public int? server_id;
    public int? blocked_entity_id;
    // For 'details', Unity's default serializer doesn't handle Dictionary<string, object> well.
    // You might serialize it to JSON string or use a custom approach if inspector visibility is key.
    // For logging, it's fine.
    public Dictionary<string, object> details;
}