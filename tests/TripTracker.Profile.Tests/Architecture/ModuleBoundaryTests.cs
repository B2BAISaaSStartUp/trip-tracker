using System.Reflection;
using TripTracker.Profile.Contracts;

namespace TripTracker.Profile.Tests.Architecture;

public class ModuleBoundaryTests
{
    private static readonly Assembly ProfileAssembly = typeof(ProfileModule).Assembly;

    [Fact]
    public void Profile_DoesNotReferenceApiDataAccessOrOtherModules()
    {
        var allowed = new HashSet<string> { "TripTracker.SharedKernel", "TripTracker.Profile" };

        var forbidden = ProfileAssembly.GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Where(n => n.StartsWith("TripTracker.", StringComparison.Ordinal) && !allowed.Contains(n))
            .ToList();

        Assert.Empty(forbidden);
    }

    [Fact]
    public void Profile_ExposesOnlyContractsAndRegistration()
    {
        var expected = new HashSet<Type>
        {
            typeof(IProfileService),
            typeof(IProfileAccount),
            typeof(ITripCountSource),
            typeof(ITravelStatisticsSource),
            typeof(TravelStatistics),
            typeof(AvatarUploadRequest),
            typeof(AvatarContent),
            typeof(AvatarLimits),
            typeof(ProfileModule),
        };

        var exported = ProfileAssembly.GetExportedTypes().ToHashSet();

        Assert.True(
            exported.SetEquals(expected),
            $"Unexpected public types: {string.Join(", ", exported.Except(expected).Select(t => t.FullName))}; "
            + $"missing: {string.Join(", ", expected.Except(exported).Select(t => t.FullName))}");
    }
}
