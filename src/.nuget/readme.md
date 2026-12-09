# Publishing NuGet packages

For packages built by GitHub Actions, run the package workflow manually and select **Publish to nuget**. The workflow builds and tests the package, then uses [NuGet Trusted Publishing](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing).

Set the GitHub Actions secret `NUGET_USER` to the NuGet.org profile username, not the email address. Configure a Trusted Publishing policy on NuGet.org for `JonasSamuelsson/Handyman` and the reusable workflow `build-test-publish-v1.yml`. Include the packages and publishing operations the workflows need in the policy scope.

To pack locally without publishing:

```sh
dotnet pack --configuration Release --include-symbols
```