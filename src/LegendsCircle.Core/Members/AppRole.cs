namespace LegendsCircle.Core.Members;

public sealed class AppRole
{
    public const string Member = "Member";
    public const string InnerCircle = "InnerCircle";
    public const string Admin = "Admin";

    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = "";
    public string NormalizedName { get; set; } = "";
    public string ConcurrencyStamp { get; set; } = Guid.NewGuid().ToString("N");
}
