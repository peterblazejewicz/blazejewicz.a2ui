---
name: spec-fact-check
description: One-pass fresh-context fact-check of SpecKit drafts and bug assessments. Runs as the mandatory after_specify, after_clarify, after_plan, and after_bug_assess hook for Blazejewicz.A2Ui. Corrects unambiguous drift in the files written by that step and reports conflicts for a decision.
---

Read `.agents/skills/spec-fact-check/SKILL.md` (from the repository root) in full and follow it.
It is the only source for this skill: make changes there, not in this wrapper.
Resolve relative paths in it against `.agents/skills/spec-fact-check/`.

Arguments: $ARGUMENTS
