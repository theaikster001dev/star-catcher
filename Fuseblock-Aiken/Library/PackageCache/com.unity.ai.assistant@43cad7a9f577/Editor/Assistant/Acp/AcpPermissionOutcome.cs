using Newtonsoft.Json;
using Unity.Relay.Editor.Acp;

namespace Unity.AI.Assistant.Editor.Acp
{
    /// <summary>
    /// Permission response outcome.
    /// </summary>
    class AcpPermissionOutcome
    {
        /// <summary>
        /// Outcome type: "selected" or "cancelled" for session/request_permission;
        /// "accepted", "rejected" or "cancelled" for cursor/create_plan
        /// </summary>
        [JsonProperty("outcome")]
        public string Outcome { get; set; }

        /// <summary>
        /// The selected option ID (only for "selected" outcome)
        /// </summary>
        [JsonProperty("optionId")]
        public string OptionId { get; set; }

        public static AcpPermissionOutcome Selected(string optionId) =>
            new() { Outcome = AcpConstants.Outcome_Selected, OptionId = optionId };

        /// <summary>
        /// URI of the saved plan (only for an "accepted" cursor/create_plan outcome)
        /// </summary>
        [JsonProperty("planUri", NullValueHandling = NullValueHandling.Ignore)]
        public string PlanUri { get; set; }

        public static AcpPermissionOutcome Cancelled() =>
            new() { Outcome = AcpConstants.Outcome_Cancelled };

        public static AcpPermissionOutcome Accepted(string planUri) =>
            new() { Outcome = AcpConstants.Outcome_Accepted, PlanUri = planUri };

        public static AcpPermissionOutcome Rejected() =>
            new() { Outcome = AcpConstants.Outcome_Rejected };
    }
}
