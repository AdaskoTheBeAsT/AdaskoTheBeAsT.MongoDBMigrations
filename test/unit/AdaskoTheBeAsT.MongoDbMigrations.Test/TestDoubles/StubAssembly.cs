using System.Reflection;

namespace AdaskoTheBeAsT.MongoDbMigrations.Test.TestDoubles;

internal sealed class StubAssembly(string? fullName, Type[] types, Exception? getTypesException = null) : Assembly
{
    public override string? FullName { get; } = fullName;

    public override Type[] GetTypes()
    {
        if (getTypesException != null)
        {
            throw getTypesException;
        }

        return types;
    }
}
