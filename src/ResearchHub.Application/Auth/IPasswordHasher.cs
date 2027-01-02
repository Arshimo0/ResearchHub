namespace ResearchHub.Application.Auth;

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string hash);

    /// <summary>True when the hash was made with fewer iterations than the current setting.</summary>
    bool NeedsRehash(string hash);
}