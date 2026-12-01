namespace PesEdit.Tests;

/// <summary>
/// Tests that create view models share the static settings-file redirect, so they run one at a time.
/// </summary>
[CollectionDefinition(Name)]
public sealed class ViewModelTests
{
    public const string Name = "View model tests";
}
