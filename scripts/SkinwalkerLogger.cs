namespace SkinwalkersCompat
{
    using BepInEx.Logging;

    public static class SkinwalkerLogger
    {
        internal static ManualLogSource logSource;

        public static void Initialize(string modGUID)
        {
            logSource = Logger.CreateLogSource(modGUID);
        }

        public static void Log(object message)
        {
            logSource?.LogInfo(message);
        }

        public static void LogVerbose(object message)
        {
            if (SkinwalkerConfig.VerboseVoiceLogging != null && SkinwalkerConfig.VerboseVoiceLogging.Value)
            {
                logSource?.LogInfo(message);
            }
            else
            {
                logSource?.LogDebug(message);
            }
        }

        public static void LogError(object message)
        {
            logSource?.LogError(message);
        }

        public static void LogWarning(object message)
        {
            logSource?.LogWarning(message);
        }
    }
}