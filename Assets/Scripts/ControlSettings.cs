using UnityEngine;

public enum ControlScheme
{
    WASD = 0,
    ClickToMove = 1
}

public static class ControlSettings
{
    private const string Key = "ControlScheme";

    public static ControlScheme Load()
    {
        return (ControlScheme)PlayerPrefs.GetInt(Key, (int)ControlScheme.WASD);
    }

    public static void Save(ControlScheme scheme)
    {
        PlayerPrefs.SetInt(Key, (int)scheme);
    }

    public static string Describe(ControlScheme scheme)
    {
        return scheme == ControlScheme.WASD ? "WASD" : "Right-click to move";
    }
}
