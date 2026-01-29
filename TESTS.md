# Testing Conventions

## Frameworks

- **TUnit** — test framework
- **Moq** — mocking
- **AwesomeAssertions** — assertions

## Naming Convention

Test methods use the pattern: `Method_ExpectedBehavior` or `Method_ExpectedBehavior_WhenCondition`

- **Method**: The method, event, or aspect being tested (e.g., `Constructor`, `OnBuildStarted`, `ClearRequested`)
- **ExpectedBehavior**: What should happen (e.g., `SetsIsBuilding`, `ClearsModelLines`, `DoesNotThrow`)
- **WhenCondition** (optional): The specific scenario or precondition (e.g., `WhenWorkspaceExists`, `WhenBuildFailed`)

## AAA Pattern

Every test follows Arrange-Act-Assert:

```csharp
[Test]
public void Method_ExpectedBehavior_WhenCondition()
{
    // Arrange
    var input = "value";

    // Act
    _sut.DoSomething(input);

    // Assert
    _sut.Model.Result.Should().Be("expected");
}
```

Sections may be combined or omitted when the intent is clear (e.g. Act+Assert in one expression, or no Arrange needed), but the mental model is always AAA.

## Subject Under Test

The object being tested is the **subject under test**, stored in the field `_sut`. Every test must execute code in `_sut` and verify a measurable outcome — either state on `_sut` itself, state on its collaborators, or calls made by `_sut` to its dependencies. Never write tests that only exercise mocks or test infrastructure without triggering `_sut` behavior.

## Avoid Redundancy

Aim for maximum coverage with minimum tests. Do not write tests that are already covered by other tests — if test A passing guarantees test B would also pass, test B is redundant.

Examples of redundant tests:
- Testing "does not clear X when state is Y" when another test already verifies "clears X only when state is Z"
- Testing "appends multiple lines" when single-line addition is already tested and no special multi-item logic exists
- Testing the same filter logic with different data when one test already covers the behavior

Use **parameterized tests** when testing the same behavior with different inputs:

```csharp
[Test]
[Arguments(DiagnosticSeverity.Error)]
[Arguments(DiagnosticSeverity.Warning)]
[Arguments(DiagnosticSeverity.Info)]
public void OnDiagnosticAdded_UpdatesCount(DiagnosticSeverity severity)
{
    // Arrange
    var diagnostic = CreateDiagnostic(severity);

    // Act
    _messenger.Send(new DiagnosticAddedMessage(diagnostic));

    // Assert
    GetCount(severity).Should().Be(1);
}
```

Keep tests focused and brief. Each test should verify one logical behavior. If a test needs extensive setup or makes many assertions, consider whether it's actually testing multiple things.
