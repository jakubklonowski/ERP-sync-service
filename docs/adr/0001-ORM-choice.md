# ADR-001: ORM choice for integration

- Status: Accepted
- Date: 2026-12-30

## Context

Integration needs ability to insert or update data in MS SQL. 
Old database has shortened, unclear table and column names and missing relations so queries need to be written by hand.
Number of events that modify data is limited.

Three considered options:
- ADO.NET - writing queries by hand with a lot of boilerplate
- Dapper - writing queries by hand but with a toolkit to make it easier to maintain than plain ADO.NET
- EF Core - the biggest of the three with largest toolkit but many of its features are not needed here (C# model, tracking changes). It manages migrations while others do not.

## Decision

Dapper is chosen as reliable, lightweight and simple tool for maintaining queries written by hand.

Other tools are good too but ADO.NET would need more boilerplate code while EF is bigger tool with way more features than this integration needs.

## Consequences

Add NuGet package for Dapper.
Errors in queries will be caught only by integration tests.
Later add NuGet package DbUp for migrations.
