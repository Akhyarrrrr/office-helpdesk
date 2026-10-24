# UI implementation notes

The interface supports two office tasks: employees report and follow their own issues; technicians review the queue and handle assigned work. Presentation must preserve API permissions, validation, draft recovery, URL filters, and return navigation.

- Keep one horizontal, role-aware navigation system and a small shared-demo notice.
- Present records as a desktop table or flat mobile entries, with real references, titles, assignment, state, priority, category, and dates.
- Prioritize the sign-in form on phones. The optional runtime demo disclosure fills fields and never submits automatically.
- Pair creation with writing guidance. Detail puts the problem and next action before supporting facts; comments and actual activity history remain distinct.
- Use short CSS motion, accessible state messages, visible focus, and reduced-motion handling. Do not delay interaction for animation.
- Document current tokens in [DESIGN.md](../DESIGN.md) and verification in [verification.md](verification.md). No generated comp is a fidelity authority for this implementation.
