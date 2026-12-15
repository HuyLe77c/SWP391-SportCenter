-- Run with sqlcmd on a local QA instance only. A collision fails before any DDL.
:ON ERROR EXIT
CREATE DATABASE [SportsCenterQA_Fix_uc6atiw0rx_Legacy];
GO
USE [SportsCenterQA_Fix_uc6atiw0rx_Legacy];
GO
CREATE TABLE dbo.Classes (ClassId int NOT NULL PRIMARY KEY, ClassName nvarchar(150));
CREATE TABLE dbo.Plans (PlanId int NOT NULL PRIMARY KEY, BenefitsJson nvarchar(max));
INSERT dbo.Classes VALUES (1, N'QA History');
INSERT dbo.Plans VALUES (1, N'[{"type":"GroupClass","value":8}]');
GO
:r BE/database/20261215_ClassRegistrationAndPriority.sql
:r BE/database/20261215_ClassRegistrationAndPriority.sql
IF NOT EXISTS(SELECT 1 FROM dbo.Classes WHERE ClassId=1 AND ClassName=N'QA History' AND RegistrationType='Both')
   THROW 51000,'class mismatch',1;
IF NOT EXISTS(SELECT 1 FROM dbo.Plans WHERE PlanId=1 AND BenefitsJson=N'[{"type":"GroupClass","value":8}]' AND Priority=1)
   THROW 51001,'plan mismatch',1;
SELECT ClassName, RegistrationType FROM dbo.Classes;
SELECT BenefitsJson, Priority FROM dbo.Plans;
GO
