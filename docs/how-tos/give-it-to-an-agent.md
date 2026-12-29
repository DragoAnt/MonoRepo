# Give it to an AI agent

The tool prints a skill in the open [Agent Skills](https://agentskills.io) format. It teaches a coding agent the commands, how to prove that the source was used, and what to leave alone.

For Claude Code, in every repository:

```sh
mkdir -p ~/.claude/skills/dragoant-monorepo
da-monorepo skill > ~/.claude/skills/dragoant-monorepo/SKILL.md
```

For one repository, use its `.claude/skills/` folder. Another agent that reads the format has a folder of its own.

## What the agent does

- It uses `da-monorepo dotnet`, which changes nothing on the machine.
- It works in the checkouts or worktrees it was given, with the list in their folder.
- It builds once without the tool before it says that it is done.

It does not run `install`, `enable` or `slnx`, or write the global list, unless you ask: those change your own builds or are for an IDE.

## For a script

`da-monorepo status --json` has what is listed, by which file, and the problems. [Exit codes](../reference/commands.md#exit-codes) are fixed.
