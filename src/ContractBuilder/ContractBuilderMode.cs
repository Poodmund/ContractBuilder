using UnityEngine;

[assembly: KSPAssembly("ContractBuilder", 0, 1)]

namespace ContractBuilder
{
    /// <summary>
    /// The Contract Builder runs inside the Mission Builder scene. This flag says whether the
    /// scene was opened from our main menu button (contract mode) or from the stock one.
    /// </summary>
    public static class ContractBuilderMode
    {
        public static bool Active;

        public const string LogPrefix = "[ContractBuilder] ";

        public static void Log(string message)
        {
            Debug.Log(LogPrefix + message);
        }

        public static void LogWarning(string message)
        {
            Debug.LogWarning(LogPrefix + message);
        }
    }
}
