using System.ComponentModel.DataAnnotations;

namespace FairPrice.Api.Models;

/// <summary>
/// The API's record of one LangGraph run. The graph state itself lives in the agent
/// service's checkpointer; ThreadId is the key used to resume it.
/// </summary>
public class PriceWorkflow
{
    public Guid Id { get; set; }
    [MaxLength(64)] public string ThreadId { get; set; } = "";
    [MaxLength(40)] public string Status { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
}
