namespace Siculingo.Domain.Gamification;

public sealed class StudyReminder
{
    public Guid UserId { get; set; }
    public bool Enabled { get; set; } = true;
    public bool Midday { get; set; }
    public bool Evening { get; set; } = true;
    public bool Streak { get; set; } = true;
    public bool Practice { get; set; } = true;
    public string? Endpoint { get; set; }
    public string? EndpointHash { get; set; }
    public string? PublicKey { get; set; }
    public string? AuthSecret { get; set; }
    public string? SecurityStamp { get; set; }
    public DateTimeOffset? LastAttemptUtc { get; set; }
    public DateTimeOffset? PreviousAttemptUtc { get; set; }
    public string? LastAttemptKind { get; set; }

    public void Disconnect()
    {
        Endpoint = EndpointHash = PublicKey = AuthSecret = SecurityStamp = null;
    }
}
