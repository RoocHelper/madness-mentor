using System;
using System.IO;
using System.Text.Json.Nodes;

namespace MadnessItemHelper
{
    /// <summary>UI language for texts made in C# ("id" Indonesian, "en" English). Saved as "bahasa" in Mentor Data\config.json.</summary>
    public static class Lang
    {
        static string _code;

        public static string Code
        {
            get
            {
                if (_code != null) return _code;
                try
                {
                    if (File.Exists(CoachPaths.Config) && JsonNode.Parse(File.ReadAllText(CoachPaths.Config)) is JsonObject o)
                        _code = o["bahasa"]?.ToString() == "en" ? "en" : "id";
                }
                catch { }
                return _code ??= "id";
            }
            set => _code = value == "en" ? "en" : "id";
        }

        public static bool En => Code == "en";

        /// <summary>Indonesian text, or the English one when the app is in English.</summary>
        public static string T(string id, string en) => En ? en : id;
    }
}
