---
name: "PR Documentation Check"
run-name: "PR Documentation Check #${{ inputs.pr_number }}"

description: >
  Analyzes a merged EF Core pull request, dispatched by the pr-docs-check orchestrator or manually,
  classifies conceptual, migration, and breaking-change documentation needs, and either opens a draft
  documentation pull request in dotnet/EntityFramework.Docs (branches pushed to
  dotnet/EntityFramework.Docs.Automation) or records why no documentation was created.
  Implementation lives in dotnet/arcade-skills/workflows/pr-docs-check.

max-turns: 50
timeout-minutes: 20

on:
  workflow_dispatch:
    inputs:
      pr_number:
        description: "Pull request number to analyze"
        required: true
        type: string
      existing_draft:
        description: "Skip an existing branch-matched PR before analysis, or refresh a bot draft only if needed"
        required: true
        type: choice
        default: skip
        options:
          - skip
          - refresh
  roles: [admin, maintainer, write]
  # The orchestrator dispatches this workflow with GITHUB_TOKEN, so its actor is github-actions[bot].
  bots: [github-actions]
  reaction: none
  status-comment: false

if: ${{ github.repository == 'dotnet/efcore' }}

permissions:
  contents: read
  issues: read
  pull-requests: read
  copilot-requests: none

concurrency:
  group: "pr-docs-check-${{ inputs.pr_number }}"
  cancel-in-progress: false
  job-discriminator: ${{ github.run_id }}

imports:
  # The import @ref and helpers-ref must stay pinned to the same dotnet/arcade-skills commit.
  - uses: dotnet/arcade-skills/workflows/pr-docs-check/pr-docs-check.md@788171a952e00c2680e9b063637744b85ffdddca
    with:
      source-repository: dotnet/efcore
      product-name: Entity Framework Core
      docs-owner: dotnet
      docs-repository-name: EntityFramework.Docs
      docs-head-repository-name: EntityFramework.Docs.Automation
      docs-content-root: entity-framework
      docs-branch-prefix: docs/efcore-pr-
      create-as-drafts: true
      marker-id: efcore-pr-docs-check
      docs-app-client-id: ${{ secrets.EFCORE_DOCS_BOT_CLIENT_ID }}
      docs-app-private-key: ${{ secrets.EFCORE_DOCS_BOT_PRIVATE_KEY }}
      docs-fork-app-client-id: ${{ secrets.EFCORE_DOCS_BOT_CLIENT_ID }}
      docs-fork-app-private-key: ${{ secrets.EFCORE_DOCS_BOT_PRIVATE_KEY }}
      # Bump once per yearly main-branch rollover.
      main-version: "12.0"
      breaking-changes-directory: entity-framework/core/what-is-new/ef-core-{version}
      release-notes-directory: entity-framework/core/what-is-new/ef-core-{version}
      helpers-ref: "788171a952e00c2680e9b063637744b85ffdddca"

engine:
  id: copilot
  env:
    COPILOT_GITHUB_TOKEN: ${{ secrets.COPILOT_CLI_TOKEN }}
---

## EF Core guidance

- EF Core documentation lives under `entity-framework/core/`. Do not modify EF6 content under `entity-framework/ef6/`.
- The table of contents is `entity-framework/toc.yml`.
- The docs don't use version monikers. When behavior is new or changed in a version, say so in prose (for example, "Starting with EF Core 12.0, ...") and keep earlier guidance intact.
- Breaking changes go in `breaking-changes.md` inside the recorded `breaking_changes_directory`. Follow that file's existing structure for the summary table and per-change sections.
- What's New content goes in `whatsnew.md` inside the recorded `release_notes_directory`. Update it only when that file already exists.
- There is no separate migration-guide folder. Upgrade actions belong in the relevant breaking-change entry or conceptual article.
- Follow `.github/copilot-instructions.md` in the docs repository, including its Markdown lint rules.