using System.Collections.Generic;

namespace ContractBuilder.Core
{
    public sealed class ExportOptions
    {
        /// <summary>CONTRACT_GROUP every exported contract belongs to.</summary>
        public string GroupName = "ContractBuilder";

        /// <summary>
        /// The GameData-relative folder exported contracts are written to. Used to build
        /// craftURL paths for spawned vessels.
        /// </summary>
        public string GameDataFolder = ContractNodes.DefaultExportFolder;

        /// <summary>False (default) = one-off contract (maxCompletions = 1). True = repeatable.</summary>
        public bool Repeatable = false;

        /// <summary>Base rewards added on top of any "Funds" action nodes in the mission.</summary>
        public double RewardFunds = 0;
        public double RewardScience = 0;
        public double RewardReputation = 0;
        public double AdvanceFunds = 0;
        public double FailureFunds = 0;
        public double FailureReputation = 0;

        /// <summary>
        /// Rewards given as a variable or expression instead of a number, by Contract Configurator key
        /// (rewardFunds...). Replaced (never changed in place) so clones don't share changes.
        /// </summary>
        public Dictionary<string, string> RewardExpressions = new Dictionary<string, string>();

        /// <summary>Days the contract stays in Mission Control before expiring (0 = CC default).</summary>
        public double MinExpiry = 0;
        public double MaxExpiry = 0;

        /// <summary>Days to complete the contract after accepting it (0 = no deadline).</summary>
        public double Deadline = 0;

        /// <summary>Optional contract agent (agency) name.</summary>
        public string Agent = null;

        /// <summary>Optional prestige: Trivial, Significant or Exceptional (empty = any). Several are allowed.</summary>
        public string[] Prestige = null;

        /// <summary>When repeatable: total completions allowed (0 = unlimited).</summary>
        public int MaxCompletions = 0;

        /// <summary>Copies offered/active at once (0 = no limit).</summary>
        public int MaxSimultaneous = 1;

        public bool Declinable = true;
        public bool Cancellable = true;
        public bool AutoAccept = false;

        /// <summary>In every chain, each step stays hidden until it's the next one (Sequence hiddenParameter).</summary>
        public bool OneStepAtATime = false;

        /// <summary>Optional contract-level celestial body.</summary>
        public string TargetBody = null;

        /// <summary>Text overrides; null = generated from the mission (description: its briefing).</summary>
        public string Description = null;

        /// <summary>Topic and subject for the story Contract Configurator generates when there's no description.</summary>
        public string Topic = null;
        public string Subject = null;
        public string Synopsis = null;
        public string CompletedMessage = null;
        public string Notes = null;

        /// <summary>
        /// Wording used where Contract Configurator can't work out the variables yet (genericTitle / genericDescription);
        /// null = made from the title and description, with each variable replaced by its "wording when unknown".
        /// </summary>
        public string GenericTitle = null;
        public string GenericDescription = null;

        /// <summary>Optional tag (for other contracts' requirements) and Mission Control sort key.</summary>
        public string Tag = null;
        public string SortKey = null;

        /// <summary>Overrides the contract's internal name (otherwise derived from the mission title).</summary>
        public string ContractNameOverride = null;

        /// <summary>
        /// Mods installed in the game (e.g. "SCANsat", "RemoteTech"), for checking mod-dependent nodes.
        /// Null = unknown (no checks).
        /// </summary>
        public ICollection<string> InstalledMods = null;

        /// <summary>Length of a day in seconds (Kerbin time: 6 hours), for working out amounts per day.</summary>
        public double DaySeconds = 21600;

        /// <summary>Celestial body lookup. Defaults to the stock solar system.</summary>
        public IBodyInfo Bodies = new StockBodies();

        public ExportOptions Clone()
        {
            return (ExportOptions)MemberwiseClone();
        }
    }
}
