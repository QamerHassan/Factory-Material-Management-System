SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = 'FactoryManagementSystem_Test' AND pid <> pg_backend_pid();
DROP DATABASE IF EXISTS "FactoryManagementSystem_Test";
CREATE DATABASE "FactoryManagementSystem_Test" WITH OWNER postgres ENCODING UTF8;
