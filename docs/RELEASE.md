# Release checklist

1. Update the version in package/meitou.json and package/README.txt. Update CHANGELOG.md. Keep the internal ID and entry point stable.
2. Follow BUILD.md and run the gameplay checks. Review the clean ZIP contents. Never include local preferences, FCS Workshop metadata, game files, client assemblies or personal paths.
3. Commit the source, docs, build script, tests, package templates and .gitignore at the repository root. Review the diff and the public commit identity.
4. Create a release tag matching the manifest, for example v1.7.0. Attach the generated full ZIP as a release asset. The automatic source archive requires compilation.
5. Download the release asset and check that extracting it into Kenshi/mods creates a single Meitou Combat Editor folder with four files.

Only publish code and assets you have the right to distribute. No redistribution license is included in this repository.






