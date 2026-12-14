using System.Text;
using System.Text.RegularExpressions;

/// <summary>
/// Cleans text typed by players (nicknames, room names, chat) before using or showing it.
/// TMP texts have rich text on, so without this "&lt;size=300&gt;" or an unclosed "&lt;b" in a
/// nickname/message would change or break the layout for everyone.
/// </summary>
public static class TextSanitizer
{
    public const int MaxChatMessageLength = 200;

    private static readonly Regex NoParseCloseTag = new Regex("</noparse>", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>Removes control characters (line breaks, tabs...), trims and cuts to maxLength.</summary>
    public static string Clean(string text, int maxLength)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;

        var builder = new StringBuilder(text.Length);
        foreach (char c in text)
        {
            if (!char.IsControl(c))
                builder.Append(c);
        }

        string cleaned = builder.ToString().Trim();

        if (maxLength > 0 && cleaned.Length > maxLength)
            cleaned = cleaned.Substring(0, maxLength).TrimEnd();

        return cleaned;
    }

    /// <summary>
    /// Text that came from a player, ready to be shown in a TMP text: cleaned, limited and with
    /// rich text tags shown literally (wrapped in &lt;noparse&gt;).
    /// </summary>
    public static string ForDisplay(string text, int maxLength)
    {
        string cleaned = Clean(text, maxLength);
        if (cleaned.Length == 0) return string.Empty;

        // A "</noparse>" typed by the player would end the protection early: break it with a zero-width space.
        cleaned = NoParseCloseTag.Replace(cleaned, "</no​parse>");

        return "<noparse>" + cleaned + "</noparse>";
    }

    public static string NicknameForDisplay(string nickname) => ForDisplay(nickname, GameManager.MaxNickNameLength);

    public static string RoomNameForDisplay(string roomName) => ForDisplay(roomName, GameManager.MaxRoomNameLength);
}
