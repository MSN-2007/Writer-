# Parallel Workstreams & Merge Order

Start with **2–3 focused agents** (not 8) using separate git worktrees (`git worktree add ../3DWriter-<task> -b agent/<task-id> main`).

## Merge Order
`Agent A -> Agent C -> Agent B -> Integrator / UI & Packaging`

1. **Agent A** lands platform/CI, locked restore, and core G-code/bounds contracts first.
2. **Agent C** lands config/privacy/migrations and the G-code simulator next.
3. **Agent B** rebases on A + C and lands layout, equations, and document import.
4. **Integrator** lands UI wiring, headless session/diagnostic extraction, docs/changelog, release verification (`pwsh scripts/verify.ps1 -Release`), and release tags.

## Workstream Briefs
- [Agent A — Platform / CI + Core G-Code, Bounds, & Profile](agent-a-gcode-ci.md)
- [Agent B — Layout, Equations, & Document Import](agent-b-layout-import.md)
- [Agent C — Config, Privacy, Migrations, & Simulator](agent-c-config-simulator.md)
- [Integrator / Lead](integrator.md)

## Coordination Rules
- Respect each workstream's **Owned Files** and **Forbidden Files** to avoid merge conflicts.
- Any cross-workstream schema change must update `docs/contracts/*.schema.json` first and be merged before downstream rebases.
- Never claim physical GRBL hardware validation until `docs/hardware-testing.md` has been executed on actual hardware.
