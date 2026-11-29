-- Runs once, when the container is first started with an empty volume (this is how the postgres image works).
-- To run it again, delete the volume: `docker compose down -v`.
--
-- Architecture (section 2.2.3 of the document): one database, with a separate PostgreSQL schema for each server module;
-- joins to tables in other modules are prohibited. Schema names match the SchemaName constants
-- in the module DbContexts. The tables themselves are created by EF Core migrations, not by this file.

CREATE EXTENSION IF NOT EXISTS postgis;

CREATE SCHEMA IF NOT EXISTS identity;
CREATE SCHEMA IF NOT EXISTS trips;
CREATE SCHEMA IF NOT EXISTS tracking;
CREATE SCHEMA IF NOT EXISTS markers;
CREATE SCHEMA IF NOT EXISTS photos;
CREATE SCHEMA IF NOT EXISTS profile;
