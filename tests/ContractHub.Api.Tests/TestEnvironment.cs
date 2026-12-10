using System.Runtime.CompilerServices;

namespace ContractHub.Api.Tests;

internal static class TestEnvironment
{
    // Npgsql tries GSS (Kerberos) encryption first, which on a domain-joined machine can stall
    // past the connect timeout. The test Postgres has no Kerberos, so skip the attempt.
    [ModuleInitializer]
    internal static void DisableGssNegotiation() =>
        Environment.SetEnvironmentVariable("PGGSSENCMODE", "disable");
}
