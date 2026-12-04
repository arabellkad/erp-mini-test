# 1. Modular monolith with schema-per-module

**Status:** accepted (2026-12-04)

## Context
The ERP will grow to many modules. Some customers will use them separately, and some modules
may later be deployed on their own.

## Decision
- One repository and one solution. Each module is a set of projects with its own PostgreSQL
  schema and `DbContext`.
- Modules communicate only through Contracts projects (interfaces, DTOs, integration events via
  a transactional outbox).
- Hosts compose modules: an all-in-one host plus optional standalone hosts.

## Consequences
- Simple local development and deployment now; a module can move to its own service later.
- There are no cross-module database joins. Reporting across modules uses contracts or a
  read model.
- Architecture tests guard the boundaries.
