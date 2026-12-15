# Contributing

Issues and focused pull requests are welcome. Use synthetic data when sharing examples.

Run the test suite before submitting changes

~~~sh
dotnet test tests/PredictionParity.Tests -c Release
~~~

For changes to packaging or the CLI, also run the PowerShell 7 smoke check

~~~powershell
pwsh -File examples/Smoke.ps1
~~~

Add tests for changed behavior and update the README and changelog when the user-facing contract changes.
