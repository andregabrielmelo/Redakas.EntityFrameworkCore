# Contributing

## Branches and commits

GitHub flow: `main` is always releasable, and work happens on short branches (`feature/<name>`,
`fix/<name>`) merged by pull request. release-please cuts releases from `main`.

Every commit is a [Conventional Commit](https://www.conventionalcommits.org/en/v1.0.0/), because
the version and the changelog come from them: `feat: …` is a minor version, `fix: …` a patch, and
a breaking change to a public type is `feat!: …` with a `BREAKING CHANGE:` footer, a major one.

## Building

```bash
dotnet build Redakas.EntityFrameworkCore.slnx
dotnet test Redakas.EntityFrameworkCore.slnx
dotnet csharpier format .
```

`Directory.Build.props` turns on the recommended analyzers and `.editorconfig` sets their
severities; any analyzer warning fails the build.

## What belongs here

- Only what isn't about one application's domain. Permissions, roles, cache tags, email templates
  and aggregates stay in the application.
- Declare the **lowest** version of a dependency that works, so the package never forces a
  consumer to upgrade. Dependabot leaves those alone (`.github/dependabot.yml`); raise one on
  purpose, and a breaking change that reaches this package's API is a major version of it.

## Releasing

1. Merge pull requests into `main`. release-please keeps a release pull request open with the next
   version and changelog.
2. Merge the release pull request. It tags the release (`v1.1.0`), and `release.yml` publishes the
   package to nuget.org with trusted publishing.
3. If publishing fails after the tag exists, fix the cause and publish that tag:
   `gh workflow run release.yml -f tag=v1.1.0`.

1.0.0 was published by hand and tagged `v1.0.0`, so release-please starts from it.

One-time setup: reserve the `Redakas` prefix on nuget.org, add a trusted publishing policy for this
repository and `release.yml`, create the `nuget` environment, and add the `NUGET_USER` secret (the
nuget.org profile name).

## Working across the Redakas packages

Each Redakas package is its own repository; one that depends on another references its published
version. To try a change before it's released:

1. Pack it into the local feed: `scripts/pack-local.sh` (`dev.1`; raise the suffix for each new
   try, since NuGet never rereads a version it has restored).
2. Let the other repositories see the feed with a `nuget.config` in the folder **above** them,
   which NuGet reads for every repository under it and which no repository commits (remove it
   when you're done):

   ```xml
   <?xml version="1.0" encoding="utf-8"?>
   <configuration>
     <packageSources>
       <add key="local" value="%USERPROFILE%/.nuget/local-feed" />
     </packageSources>
   </configuration>
   ```

   (On Linux and macOS, write the path out: `/home/you/.nuget/local-feed`.)
3. Reference the `-dev` version in the other repository's `Directory.Packages.props` and run
   `dotnet restore --force-evaluate`, which also rewrites its lock files.

Before that repository releases, the reference must name a published version: release this one
first, then move the reference and restore again (nuget.org signs packages, so a published
package's hash differs from the local build's).
