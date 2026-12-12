using ContractBuilder.Core;

namespace ContractBuilder
{
    /// <summary>
    /// Export options used by the plugin. Contract-level settings (rewards, repeatability, texts...)
    /// come from the Contract Settings node on the canvas, which overrides these defaults; the
    /// defaults only matter for a project without that node.
    /// </summary>
    public static class ContractSettings
    {
        /// <summary>CONTRACT_GROUP every exported contract belongs to.</summary>
        public const string GroupName = "ContractBuilder";

        public static ExportOptions DefaultExportOptions()
        {
            return new ExportOptions
            {
                GroupName = GroupName,
                GameDataFolder = ContractNodes.DefaultExportFolder,
                RewardFunds = 10000,
                RewardReputation = 5,
                FailureReputation = 5,
                Bodies = new KspBodyInfo(),
                InstalledMods = ModSupport.Installed,
                DaySeconds = KSPUtil.dateTimeFormatter != null ? KSPUtil.dateTimeFormatter.Day : 21600,
            };
        }
    }
}
