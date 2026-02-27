// In Scripts/SimulationViewConfig.cs
using UnityEngine;

public static class SimulationViewConfig
{
    // Colors (adjust hex codes to Unity Color objects)
    public static Color COLOR_WHITE = Color.white;
    public static Color COLOR_BLACK = Color.black;
    public static Color COLOR_RED = Color.red;
    public static Color COLOR_GREEN = Color.green;
    public static Color COLOR_BLUE = Color.blue;
    public static Color COLOR_YELLOW = Color.yellow;
    public static Color COLOR_LIGHT_GREY = new Color(0.827f, 0.827f, 0.827f); // D3D3D3
    public static Color COLOR_DARK_GREY = new Color(0.196f, 0.196f, 0.196f); // 323232
    public static Color COLOR_ORANGE = new Color(1f, 0.647f, 0f);      // FFA500
    public static Color COLOR_PURPLE = new Color(0.502f, 0f, 0.502f);   // 800080

    public static Color COLOR_AWAITING_WORKER_BORDER = new Color(1f, 0.549f, 0f); // FF8C00
    public static Color COLOR_OUTPUT_BLOCKED_BORDER = new Color(0.863f, 0.078f, 0.235f); // DC143C
    public static Color COLOR_WORKER_ICON = new Color(0.255f, 0.412f, 0.910f); // 4169E1 - RoyalBlue
    public static Color COLOR_WORKER_BACKGROUND = new Color(0.878f, 0.910f, 1f);   // E0E8FF

    public static Color GetEntityColor(string jobClass)
    {
        switch (jobClass)
        {
            case "SheetMetalPart": return COLOR_ORANGE;
            case "ClassA": return COLOR_ORANGE;
            case "ClassB": return COLOR_PURPLE;
            case "default_part": return COLOR_PURPLE;
            default: return COLOR_DARK_GREY;
        }
    }

    // Dimensions (in Unity units)
    public static float NODE_BASE_WIDTH = 2.0f; // Adjust to your scene scale
    public static float NODE_BASE_HEIGHT = 1.0f;
    public static float ENTITY_RADIUS_VISUAL = 15f; // Visual radius in Unity units
    public static float SERVER_SLOT_VISUAL_SIZE = ENTITY_RADIUS_VISUAL * 2f + 0.05f;
    public static float SERVER_SLOT_MARGIN = 0.05f;
    public static float QUEUE_VISUAL_OFFSET_X = -(NODE_BASE_WIDTH / 2f + ENTITY_RADIUS_VISUAL + 0.2f);
    public static float QUEUE_ITEM_SPACING_Y = ENTITY_RADIUS_VISUAL * 2.5f;
    public static int MAX_QUEUE_ITEMS_TO_DISPLAY = 5;

    public static float WORKER_ICON_VISUAL_SIZE = 0.2f;
    public static float WORKER_VISUAL_SPACING = 0.25f;

    public static float VISUAL_TRANSIT_SPEED = 2.0f; // Unity units per second for visual movement

    public static float TransitAnimationDurationSimTime = 2.0f; // From React config
    public static float VisualTransitSpeed = 2.0f; // Unity units per second for visual movement
}