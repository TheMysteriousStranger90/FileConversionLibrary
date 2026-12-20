# GitHub Actions Workflows

This repository uses GitHub Actions for CI/CD automation. All workflows install the .NET SDK
pinned by `global.json` and build `FileConversionLibrary.slnx`.

## Workflows

### 1. **CI** (`ci.yml`)
Runs on every push and pull request to `develop` and `master` branches.
- ✅ Builds the solution (.NET 10)
- ✅ Runs all unit tests
- ✅ Collects code coverage
- ✅ Packs the library and runs **Package Validation** against the published 1.8.0 baseline
  (any accidental breaking change of the public API fails the build)
- ✅ Uploads test results as artifacts

### 2. **CodeQL Security Scan** (`codeql.yml`)
Runs on push, pull request, and weekly schedule (Monday 03:00 UTC).
- 🔒 Analyzes C# code for security vulnerabilities
- 🔍 Detects code quality issues
- 📊 Uploads results to GitHub Security tab

### 3. **Publish to NuGet** (`nuget-publish.yml`)
Publishes to NuGet.org and GitHub Packages when a GitHub release is published (or manually).
- 📦 Extracts and validates the version from the release tag (e.g., `v1.9.0`)
- 🔨 Builds, tests and packs the library (`.nupkg` + `.snupkg` symbols)
- 🔑 Gets a short-lived nuget.org API key via **Trusted Publishing** (GitHub OIDC), no stored API key
- 📤 Publishes to NuGet.org and GitHub Packages
- 💾 Saves packages as a workflow artifact and attaches them to the release

## Setup Instructions

### NuGet Trusted Publishing (one-time)

Publishing uses [nuget.org Trusted Publishing](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing):
the workflow exchanges a GitHub OIDC token for a temporary API key that is valid for 1 hour.
No long-lived API key is stored in the repository, and nothing needs to be rotated.

1. Sign in to **nuget.org** → your username → **Trusted Publishing** → **Create**:
   - **Repository Owner:** `TheMysteriousStranger90`
   - **Repository:** `FileConversionLibrary`
   - **Workflow File:** `nuget-publish.yml` (file name only, without `.github/workflows/`)
   - **Environment:** `production` (matches `environment:` in the workflow)
   - **Packages:** `FileConversionLibrary`
2. In GitHub → **Settings** → **Secrets and variables** → **Actions**, add the repository secret:
   - **Name:** `NUGET_USER`
   - **Value:** your nuget.org **profile name** (not your email address)
3. A new policy can show as *temporarily active for 7 days* until the first successful publish
   locks it to the repository. If the window expires, restart it from the same page.

The workflow job needs `permissions: id-token: write` (already set). The old `NUGET_API_KEY`
secret is not used any more and can be deleted after the first successful publish, together with
the old key at https://www.nuget.org/account/apikeys.

### Creating a Release

To publish a new version to NuGet:

1. Update `Version`, `AssemblyVersion`, `FileVersion` and `PackageReleaseNotes` in
   `src/FileConversionLibrary/FileConversionLibrary.csproj`
2. Merge `develop` into `master` and push
3. Create a tag and a GitHub release:
   ```bash
   git tag v1.9.0
   git push origin v1.9.0
   ```
4. Go to GitHub → **Releases** → **Draft a new release**, choose the tag `v1.9.0`, add release notes
5. Click **Publish release**

The `nuget-publish.yml` workflow will automatically:
- Extract the version from the tag
- Build, test and pack the project (with package validation)
- Log in to nuget.org through Trusted Publishing and push the package and symbols
- Push the package to GitHub Packages
- Attach `.nupkg` and `.snupkg` to the release

### Manual Publishing

You can also trigger publishing manually:

1. Go to **Actions** → **Publish to NuGet**
2. Click **Run workflow**
3. Enter version (e.g., `1.9.0`)
4. Click **Run workflow**

Do not push packages from a local machine.

## Status Badges

Add these to your README.md:

```markdown
[![CI](https://github.com/TheMysteriousStranger90/FileConversionLibrary/actions/workflows/ci.yml/badge.svg)](https://github.com/TheMysteriousStranger90/FileConversionLibrary/actions/workflows/ci.yml)
[![CodeQL](https://github.com/TheMysteriousStranger90/FileConversionLibrary/actions/workflows/codeql.yml/badge.svg)](https://github.com/TheMysteriousStranger90/FileConversionLibrary/actions/workflows/codeql.yml)
[![NuGet](https://img.shields.io/nuget/v/FileConversionLibrary.svg)](https://www.nuget.org/packages/FileConversionLibrary/)
```

## Requirements

- **.NET 10.0** SDK (pinned by `global.json`)
- **Ubuntu latest** runner
- **nuget.org Trusted Publishing policy** and the `NUGET_USER` secret (for publishing)
