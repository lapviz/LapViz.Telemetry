# Contributing to LapViz.Telemetry

Thanks for considering contributing to **LapViz.Telemetry**!  
We welcome bug reports, feature requests, and code contributions.

## Table of Contents
- [Code of Conduct](#code-of-conduct)
- [Prerequisites](#prerequisites)
- [How to contribute](#how-to-contribute)
  - [Reporting bugs](#reporting-bugs)
  - [Requesting features](#requesting-features)
  - [Submitting changes](#submitting-changes)
  - [Circuits](#circuits)
- [Coding guidelines](#coding-guidelines)
  - [Code style](#code-style)
  - [Dependencies](#dependencies)
  - [Unit tests](#unit-tests)
- [Pull request process](#pull-request-process)
- [Acknowledgement](#acknowledgement)

---

## Code of Conduct
By participating in this project you agree to follow our [Code of Conduct](CODE_OF_CONDUCT.md).

---

## Prerequisites
By contributing, you confirm that:
- The contribution is your own original work.
- You have the right to license the work under the same license as the project (MIT).
- You agree that your contribution will be published under the terms of the project’s [LICENSE](LICENSE.md).

---

## How to contribute

### Reporting bugs
- Check the [issue tracker](https://github.com/lapviz/lapviz.telemetry/issues) to avoid duplicates.
- When reporting, include:
  - Steps to reproduce
  - Expected behavior
  - Actual behavior
  - Environment details (.NET version, OS, etc.)

### Requesting features
- Open an issue with the `enhancement` label.
- Clearly describe the problem the feature solves and potential implementation ideas.

### Submitting changes
1. Fork the repository.
2. Create a branch: `git checkout -b feature/my-feature`.
3. Make your changes.
4. Run all tests locally (`dotnet test`).
5. Commit with a clear message.
6. Push and open a Pull Request (PR) against the `main` branch.

### Circuits
This repository holds no circuit data: the library times sessions on the circuits that the application supplies.
The open LapViz circuit data is drawn and checked on [lapviz.com](https://lapviz.com/circuits) and published in
[LapViz.Circuits](https://github.com/lapviz/LapViz.Circuits) (`data/circuits.json`, CC BY 4.0). Do not open a pull
request about circuit data here, nor in LapViz.Circuits by hand: its file is updated from lapviz.com.

To add or correct a circuit, use the circuit editor of lapviz.com. No account is needed:
- **New circuit:** [lapviz.com/circuitsubmit](https://lapviz.com/circuitsubmit). Place the start/finish line and the
  sector lines on the map.
- **Correction:** open the circuit on [lapviz.com/circuits](https://lapviz.com/circuits) and click *Propose a correction*.

A maintainer reviews each proposal on lapviz.com. Once it is accepted, it reaches
[LapViz.Circuits](https://github.com/lapviz/LapViz.Circuits) with its next update. Leave an e-mail address in the form if you want to know when your proposal is reviewed.

**Rules for circuit contributions.** When you send a proposal, you confirm that:
- you drew it yourself, from your own laps, your knowledge of the track or sources that allow it, and did not copy it
  from another app, a database, or map or satellite imagery whose terms forbid it;
- you grant Mengal SRL a perpetual, worldwide, irrevocable and royalty-free licence to use, modify and publish it
  under any licence, including the MIT licence of this project.

---

## Coding guidelines

### Code style
- Follow [Microsoft .NET coding conventions](https://learn.microsoft.com/en-us/dotnet/csharp/fundamentals/coding-style/coding-conventions).
- Use `dotnet format` to clean up whitespace and formatting.
- No unrelated reformatting in PRs.

### Dependencies
- Keep dependencies minimal.  
- LapViz libraries should generally only depend on .NET BCL and explicitly approved packages.

### Unit tests
- All new code must include unit tests where applicable.
- Run `dotnet test` before submitting PRs.
- Do not break existing tests.

---

## Pull request process
- Ensure your branch builds successfully with no warnings or errors.
- Ensure all tests are passing (`dotnet test`).
- Update documentation if needed.
- Reference related issues in the PR description.
- Be responsive to feedback from maintainers.
- PRs may require rebasing if `main` has moved forward.

---

## Acknowledgement
This guide is based on community best practices, GitHub templates, and other open source projects.  
Thank you for contributing to LapViz 🚀
