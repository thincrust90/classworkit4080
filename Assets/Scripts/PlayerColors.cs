using UnityEngine;
using Photon.Realtime;

public static class PlayerColors
{
    private static readonly Color[] Palette =
    {
        new Color(1.00f, 0.85f, 0.20f),
        new Color(0.45f, 0.90f, 0.30f)
    };

    public static Color For(Player player)
    {
        if (player == null) return Color.white;
        return Palette[(player.ActorNumber-1) % Palette.Length];
    }

    public static string ColoredName(Player player)
    {
        if (player == null) return "";
        string hex = ColorUtility.ToHtmlStringRGB(For(player));
        return $"<color=#{hex}FF><noparse>{player.NickName}</noparse></color>";
    }
}
