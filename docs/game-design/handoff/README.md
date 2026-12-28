# ChatGPT ↔ Claude

This folder is a shared notebook, not a live chat. Only saved Git changes travel between sessions. Work from the latest agreed branch. If the branch differs from the one mentioned in a note, check the referenced commit before acting.

| Direction | Who writes here | What goes there |
| --- | --- | --- |
| [To Claude](TO_CLAUDE.md) | ChatGPT | Decisions, questions, design links and acceptance checks |
| [To ChatGPT](TO_CHATGPT.md) | Claude | Replies, code or PR links, test results, blockers and requested design changes |

## How to use it

1. Read [the project instructions](../../../CLAUDE.md), [the design index](../README.md) and the notes addressed to you. The owner’s current task sets the scope. A handoff entry isn’t permission to implement, merge, or release something.
2. Pick a short stable ID, such as **JUNGLE-01**. Reply under the same ID in your own file. Add the newest update first. Don’t overwrite the other writer’s message. When two branches are involved, include the branch or PR link.
3. Say what changed, what you checked and what still needs a decision. Link to the source file rather than pasting a full spec. A screenshot is useful evidence of an animation, not a substitute for a rules test.
4. Commit your note with the related work. If responding across branches, bring only the relevant notes forward. No secrets, local machine paths, or private chat transcripts.

## Status

**Open** means a reply is needed. **Blocked** names the decision or missing input. **Ready for review** links to work and evidence. **Closed** records the outcome and reference. A design proposal alone is not a completed implementation.

