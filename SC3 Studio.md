# SC3 Studio

> [!summary] Unofficial Windows companion app for the FIFINE AmpliGame SC3
> Phase 1 (hardware discovery) is done: the SC3's faders and buttons sent no HID reports, and only the pads show up (as audio bursts). Phase 2 builds a software mixer that does not depend on the SC3; its audio engine exists, the mixer screen does not yet. This vault separates what is built from what is verified.

> [!tip] Pick up where you left off
> [Resume checkpoint](Project/Resume%20Checkpoint.md) · [Work queue](WORK_QUEUE.md) · [Latest verification: P5-2 profile picker](Verification/P5-2%20Profile%20Picker.md)

## Start here

| Note | What it covers |
| --- | --- |
| [Project map](Project/Project%20Map.md) | Scope, phases and status |
| [Work queue](WORK_QUEUE.md) | Tasks, owners, status and commits |
| [Hardware support](Product/Hardware%20Support.md) | What is verified on the SC3 |
| [System map](Engineering/System%20Map.md) | Projects, layers, threads |
| [Getting started](Reference/Getting%20Started.md) | Build, test, run |
| [Verification index](Verification/Verification%20Index.md) | Tests, evidence and limits |
| [Development timeline](Changelog/Development%20Timeline.md) | Dated changes with evidence |
| [Needs Jan](Project/Needs%20Jan.md) | Open decisions |

## Browse by area

> [!example]- Product: what the app does
> [Mixer and per-app volume](Product/Mixer%20and%20Per-App%20Volume.md) · [Themes](Product/Themes.md) · [Design system](DESIGN.md) · [Volume curves and fine control](Product/Volume%20Curves%20and%20Fine%20Control.md) · [Hardware support](Product/Hardware%20Support.md) · [Pads](Product/Pads.md)

> [!abstract]- Engineering: how it is built
> [System map](Engineering/System%20Map.md) · [Hardware safety](Engineering/Hardware%20Safety.md) · [Local data and privacy](Engineering/Local%20Data%20and%20Privacy.md) · [Architecture](ARCHITECTURE.md)

> [!info]- Reference: guides
> [Getting started](Reference/Getting%20Started.md) · [Diagnostic utility](Reference/Diagnostic%20Utility.md) · [Hardware research](HARDWARE_RESEARCH.md) · [README](README.md)

> [!success]- Verification: evidence and limits
> [Verification index](Verification/Verification%20Index.md) · [P1-1 solution skeleton](Verification/P1-1%20Solution%20Skeleton.md) · [P1-2 diagnostic utility](Verification/P1-2%20Diagnostic%20Utility.md) · [P1-3 hardware test run](Verification/P1-3%20Hardware%20Test%20Run.md) · [P2-1 audio engine](Verification/P2-1%20Audio%20Engine.md) · [P2-2 curves, settings and logging](Verification/P2-2%20Curves%20Settings%20and%20Logging.md) · [P2-3 mixer view models](Verification/P2-3%20Mixer%20View%20Models.md)

> [!question]- Project: scope and plan
> [Project map](Project/Project%20Map.md) · [Resume checkpoint](Project/Resume%20Checkpoint.md) · [Needs Jan](Project/Needs%20Jan.md) · [Roadmap](ROADMAP.md) · [Work queue](WORK_QUEUE.md) · [Vault maintenance](Project/Vault%20Maintenance.md)

> [!note]- Changelog: what changed
> [Development timeline](Changelog/Development%20Timeline.md) · [Changelog (short, user-facing)](CHANGELOG.md)

## Explore the graph

Press **Ctrl+G** (or the graph button in the ribbon) in Obsidian. The **SC3 Studio Graph** plugin opens a 3D "brain" of the notes: Project in the frontal lobe, Product and Engineering in the parietal lobe, Verification in the temporal lobe, Reference in the occipital lobe, the Changelog in the cerebellum, and this home note in the stem. Larger nodes have more incoming links. The **Brain** and **Clusters** buttons switch layouts. How to refresh it: [Vault maintenance](Project/Vault%20Maintenance.md#refresh-the-graph).
