using System.Reflection;
using TripTracker.Administration.Contracts;

namespace TripTracker.Administration.Tests.Architecture;

public class ModuleBoundaryTests
{
    private static readonly Assembly AdministrationAssembly = typeof(AdministrationModule).Assembly;

    [Fact]
    public void Administration_ReferencesOnlySharedKernelIdentityAndTrips()
    {
        var references = AdministrationAssembly.GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Where(n => n.StartsWith("TripTracker.", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .ToList();

        Assert.Equal(["TripTracker.Identity", "TripTracker.SharedKernel", "TripTracker.Trips"], references);
    }

    [Fact]
    public void Administration_ExposesOnlyContractsAndRegistration()
    {
        var expected = new HashSet<Type>
        {
            typeof(IAdminService),
            typeof(IStorageStatisticsSource),
            typeof(AdministrationModule),
        };

        var exported = AdministrationAssembly.GetExportedTypes().ToHashSet();

        Assert.True(
            exported.SetEquals(expected),
            $"Unexpected public types: {string.Join(", ", exported.Except(expected).Select(t => t.FullName))}; "
            + $"missing: {string.Join(", ", expected.Except(exported).Select(t => t.FullName))}");
    }
}
