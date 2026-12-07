# CI/CD setup

This pipeline is adapted from the reusable Unity validation and native test workflow used in OUTCLASSIFIED. It does not import that game's source, private module policy, or tooling.

## Before the first Unity commit

Create the Unity project at the repository root. Commit Assets (including .meta files), Packages/manifest.json, Packages/packages-lock.json, and ProjectSettings. Use Visible Meta Files and Force Text serialization. The Editor version is read from ProjectSettings/ProjectVersion.txt. Add at least one passing EditMode and PlayMode test using Unity Test Framework; the workflow rejects zero passing tests. Enable an appropriate scene in the Unity Build Profile for the Windows build.

Under Settings > Secrets and variables > Actions add UNITY_LICENSE, UNITY_EMAIL, and UNITY_PASSWORD following https://game.ci/docs/github/activation/. Do not commit credentials. Fork pull requests run file checks only; Unity tests use credentials only for trusted repository branches. The repository is public, so uploaded artifacts and logs should contain no private material.

## Checks and delivery

- Every branch push and PR targeting main/develop: file validation, then native Unity compilation and tests when a Unity project exists.
- File validation checks conflict markers, settings, submodules, metadata pairing and GUIDs, generated directories and IDE project files, and oversized Git blobs. A repository without a Unity project runs generic file checks only; Unity-specific checks and jobs are skipped explicitly. Partial or removed Unity project structure is rejected.
- Successful pushes to main, or a manual run on main with build enabled, produce a Windows player artifact. No automatic external deployment or release publishing.
- Test results and successful Windows builds are retained for seven days under Actions.
- Require both Validate Unity project files and Unity compile and tests for merging after project initialization and a successful trusted run. Do not consider a skipped Unity job a successful test run. Repository rules must be configured separately.
- Project-specific architecture rules, engine-free simulation tests, and the source game's Roslyn/scaffold ownership tooling are intentionally not copied. Add project-specific rules only when the project defines its own module and test structure.
