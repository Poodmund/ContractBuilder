using System.Collections.Generic;
using System.Text;

namespace ContractBuilder.Core
{
    public enum IssueSeverity
    {
        /// <summary>Informational: something was approximated.</summary>
        Note,
        /// <summary>Something was dropped (e.g. score or camera nodes). Export still goes ahead.</summary>
        Warning,
        /// <summary>Blocks the export.</summary>
        Error,
    }

    public sealed class ExportIssue
    {
        public IssueSeverity Severity;
        public string NodeTitle;
        public string NodeId;
        public string Message;

        public override string ToString()
        {
            string where = string.IsNullOrEmpty(NodeTitle) ? "" : "[" + NodeTitle + "] ";
            return Severity.ToString().ToUpperInvariant() + ": " + where + Message;
        }
    }

    public sealed class ExportReport
    {
        public readonly List<ExportIssue> Issues = new List<ExportIssue>();
        public string MissionTitle;
        public string ContractName;

        public bool Blocked
        {
            get
            {
                foreach (var i in Issues) if (i.Severity == IssueSeverity.Error) return true;
                return false;
            }
        }

        public int Count(IssueSeverity s)
        {
            int c = 0;
            foreach (var i in Issues) if (i.Severity == s) c++;
            return c;
        }

        public void Error(MissionNode node, string message) { Add(IssueSeverity.Error, node, message); }
        public void Warn(MissionNode node, string message) { Add(IssueSeverity.Warning, node, message); }
        public void Note(MissionNode node, string message) { Add(IssueSeverity.Note, node, message); }

        public void Add(IssueSeverity severity, MissionNode node, string message)
        {
            // Avoid repeating the same message for the same node (graphs can revisit nodes via branches)
            foreach (var existing in Issues)
            {
                if (existing.Severity == severity && existing.Message == message &&
                    existing.NodeId == (node != null ? node.Id : null)) return;
            }
            Issues.Add(new ExportIssue
            {
                Severity = severity,
                NodeTitle = node != null ? node.DisplayName : null,
                NodeId = node != null ? node.Id : null,
                Message = message,
            });
        }

        public string ToText()
        {
            var sb = new StringBuilder();
            sb.AppendLine("Mission: " + MissionTitle);
            sb.AppendLine(Blocked
                ? "Result: BLOCKED - this mission can't be exported as a contract."
                : "Result: OK - contract " + ContractName);
            sb.AppendLine(string.Format("{0} error(s), {1} warning(s), {2} note(s)",
                Count(IssueSeverity.Error), Count(IssueSeverity.Warning), Count(IssueSeverity.Note)));
            foreach (var sev in new[] { IssueSeverity.Error, IssueSeverity.Warning, IssueSeverity.Note })
            {
                foreach (var i in Issues)
                {
                    if (i.Severity == sev) sb.AppendLine("  " + i);
                }
            }
            return sb.ToString();
        }
    }
}
