using MoissonMontreal.Api.Data;

namespace MoissonMontreal.Tests.Fixtures;

/// <summary>
/// Password store of a test computer, which exists on every system and leaves nothing on the disk.
/// </summary>
public sealed class MemoryPasswordStore : IPasswordStore
{
    public string? Password { get; set; }

    public string? Read() => Password;

    public void Save(string password) => Password = password;
}
