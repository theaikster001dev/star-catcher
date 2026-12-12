using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using Unity.Relay.Editor.Acp;

namespace Unity.AI.Assistant.Editor.Acp
{
    /// <summary>
    /// Handles Cursor's blocking <c>cursor/create_plan</c> request, which Cursor sends at the end of
    /// Plan mode and waits on until the client accepts, rejects or cancels the plan.
    /// The request is shown to the user as a permission prompt (the plan markdown goes in
    /// <c>rawInput.plan</c>, which the permission UI renders), and the user's choice is mapped back to
    /// the create_plan outcome. An accepted plan is saved under <see cref="PlansRelativePath"/>.
    /// </summary>
    static class AcpCursorPlan
    {
        /// <summary>
        /// Plans folder relative to the project root. Matches Unity's own Plan mode
        /// (PlanModeTools.PlansRelativePath), which this assembly cannot reference.
        /// </summary>
        internal const string PlansRelativePath = "Assets/Plans";

        internal const string AcceptOptionId = "accept";
        internal const string RejectOptionId = "reject";

        const string k_DefaultName = "plan";
        const int k_MaxTitleLength = 80;

        // Basenames Windows reserves for devices, even with an extension (CON.md is still CON)
        static readonly Regex s_ReservedWindowsName = new("^(con|prn|aux|nul|com[0-9]|lpt[0-9])$", RegexOptions.Compiled);

        /// <summary>
        /// Builds a permission request from a <c>cursor/create_plan</c> JSON-RPC request.
        /// Returns false when the payload is not a create_plan request with an id.
        /// </summary>
        public static bool TryCreatePermissionRequest(string sessionId, JObject payload, out AcpPermissionRequest request)
        {
            request = null;

            if (payload?["method"]?.ToString() != AcpConstants.Method_CursorCreatePlan)
                return false;

            var id = payload["id"];
            if (id == null || id.Type == JTokenType.Null)
                return false;

            var planParams = payload["params"] as JObject ?? new JObject();
            var name = planParams["name"]?.ToString();
            var toolCallId = planParams["toolCallId"]?.ToString();

            request = new AcpPermissionRequest
            {
                SessionId = sessionId,
                RequestId = id,
                ToolCall = new AcpToolCall
                {
                    ToolCallId = string.IsNullOrEmpty(toolCallId) ? $"create_plan-{id}" : toolCallId,
                    Title = ToDisplayTitle(name),
                    ToolName = AcpConstants.Method_CursorCreatePlan,
                    RawInput = new JObject
                    {
                        ["plan"] = planParams["plan"]?.ToString() ?? string.Empty,
                        ["name"] = name,
                        ["overview"] = planParams["overview"]?.ToString()
                    }
                },
                Options = new[]
                {
                    new AcpPermissionOption { OptionId = AcceptOptionId, Name = "Accept plan", Kind = AcpPermissionMapping.AllowOnceKind },
                    new AcpPermissionOption { OptionId = RejectOptionId, Name = "Reject plan", Kind = AcpPermissionMapping.RejectOnceKind }
                },
                CursorPlanParams = planParams
            };

            return true;
        }

        /// <summary>
        /// Maps the user's permission choice to the create_plan outcome. When the plan is accepted,
        /// <paramref name="savePlan"/> is called with the plan params and returns the saved plan's URI,
        /// or null if it could not be saved (the plan is still accepted).
        /// </summary>
        public static AcpPermissionOutcome ToCreatePlanOutcome(AcpPermissionOutcome permissionOutcome, JObject planParams, Func<JObject, string> savePlan)
        {
            if (permissionOutcome?.Outcome != AcpConstants.Outcome_Selected)
                return AcpPermissionOutcome.Cancelled();

            if (permissionOutcome.OptionId == AcceptOptionId)
                return AcpPermissionOutcome.Accepted(savePlan?.Invoke(planParams));

            return AcpPermissionOutcome.Rejected();
        }

        /// <summary>
        /// Writes the plan to a new markdown file under <see cref="PlansRelativePath"/> in
        /// <paramref name="projectRoot"/> and returns its absolute path. Never overwrites an existing file.
        /// </summary>
        public static string WritePlanFile(string projectRoot, JObject planParams)
        {
            var plansDir = Path.Combine(projectRoot, PlansRelativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(plansDir);

            var baseName = ToFileName(planParams?["name"]?.ToString());
            var path = Path.Combine(plansDir, baseName + ".md");
            for (var i = 2; File.Exists(path); i++)
                path = Path.Combine(plansDir, $"{baseName}-{i}.md");

            File.WriteAllText(path, BuildMarkdown(planParams));
            return path;
        }

        internal static string ToFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return k_DefaultName;

            var slug = Regex.Replace(name.Trim().ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
            if (slug.Length > 60)
                slug = slug.Substring(0, 60).Trim('-');

            if (slug.Length == 0)
                return k_DefaultName;

            // CON, AUX, LPT1 and the like cannot be ordinary files on Windows: keep them apart
            return s_ReservedWindowsName.IsMatch(slug) ? $"{k_DefaultName}-{slug}" : slug;
        }

        /// <summary>
        /// Plan name as shown in the permission prompt title, which is rich text: rich-text tag
        /// delimiters are removed so the agent's name cannot restyle the prompt, and the length is capped.
        /// </summary>
        internal static string ToDisplayTitle(string name)
        {
            var title = (name ?? string.Empty).Replace("<", string.Empty).Replace(">", string.Empty).Trim();
            if (title.Length > k_MaxTitleLength)
                title = title.Substring(0, k_MaxTitleLength).TrimEnd() + "...";

            return title.Length == 0 ? "Plan" : title;
        }

        internal static string BuildMarkdown(JObject planParams)
        {
            var builder = new StringBuilder();
            var plan = planParams?["plan"]?.ToString();
            if (!string.IsNullOrEmpty(plan))
                builder.AppendLine(plan.TrimEnd());

            var todos = (planParams?["todos"] as JArray)?
                .OfType<JObject>()
                .Where(t => !string.IsNullOrWhiteSpace(t["content"]?.ToString()))
                .ToList();

            if (todos is { Count: > 0 })
            {
                if (builder.Length > 0)
                    builder.AppendLine();
                builder.AppendLine("## To-dos");
                builder.AppendLine();
                foreach (var todo in todos)
                {
                    var done = todo["status"]?.ToString() == AcpConstants.Status_Completed ? "x" : " ";
                    builder.AppendLine($"- [{done}] {todo["content"]}");
                }
            }

            return builder.ToString();
        }
    }
}
