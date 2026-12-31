namespace MahjongCodex.Domain.Tests;

public sealed class BuildTests
{
    [Xunit.Fact]
    public void DomainAssemblyIsIndependentOfWindowsDesktop()
    {
        var domain = System.Reflection.Assembly.Load("MahjongCodex.Domain");
        Xunit.Assert.DoesNotContain(domain.GetReferencedAssemblies(),
            a => a.Name is "PresentationCore" or "PresentationFramework" or "WindowsBase");
    }
}
