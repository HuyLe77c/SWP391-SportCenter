using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SportsCenterManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSePayPayments : Migration
    {
        private static readonly string[] TransactionKey = ["IsTest", "ProviderTransactionId"];
        private static readonly string[] ExpiryKey = ["Method", "Status", "ExpiresAt"];
        private static readonly string[] EventIndexKey = ["Disposition", "ReceivedAt"];
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Payments_Method",
                schema: "dbo",
                table: "Payments");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Payments_PaidAt",
                schema: "dbo",
                table: "Payments");

            migrationBuilder.AlterColumn<string>(
                name: "Method",
                schema: "dbo",
                table: "Payments",
                type: "varchar(20)",
                nullable: false,
                defaultValue: "Cash",
                oldClrType: typeof(string),
                oldType: "varchar(4)",
                oldDefaultValue: "Cash");

            migrationBuilder.AddColumn<string>(
                name: "AccountHolder",
                schema: "dbo",
                table: "Payments",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BankAccountNumber",
                schema: "dbo",
                table: "Payments",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BankCode",
                schema: "dbo",
                table: "Payments",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BankSubAccount",
                schema: "dbo",
                table: "Payments",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiresAt",
                schema: "dbo",
                table: "Payments",
                type: "datetime2(3)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FulfillmentSnapshotJson",
                schema: "dbo",
                table: "Payments",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsTest",
                schema: "dbo",
                table: "Payments",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Provider",
                schema: "dbo",
                table: "Payments",
                type: "varchar(20)",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "ProviderTransactionId",
                schema: "dbo",
                table: "Payments",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TransferReference",
                schema: "dbo",
                table: "Payments",
                type: "varchar(60)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "SePayPaymentEvents",
                schema: "dbo",
                columns: table => new
                {
                    ProviderTransactionId = table.Column<long>(type: "bigint", nullable: false),
                    IsTest = table.Column<bool>(type: "bit", nullable: false),
                    Gateway = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    AccountNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    SubAccount = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    TransactionAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ReceivedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    Direction = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    TransferReference = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    ReferenceCode = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    PaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Disposition = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    PayloadDigest = table.Column<string>(type: "char(64)", nullable: false),
                    PayloadConflictCount = table.Column<int>(type: "int", nullable: false),
                    LastConflictAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SePayPaymentEvents", x => new { x.IsTest, x.ProviderTransactionId });
                    table.ForeignKey(
                        name: "FK_SePayPaymentEvents_Payments_PaymentId",
                        column: x => x.PaymentId,
                        principalSchema: "dbo",
                        principalTable: "Payments",
                        principalColumn: "PaymentId");
                });

            migrationBuilder.CreateIndex(
                name: "IX_Payments_IsTest_ProviderTransactionId",
                schema: "dbo",
                table: "Payments",
                columns: TransactionKey,
                unique: true,
                filter: "ProviderTransactionId IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Payments_Method_Status_ExpiresAt",
                schema: "dbo",
                table: "Payments",
                columns: ExpiryKey);

            migrationBuilder.CreateIndex(
                name: "IX_Payments_TransferReference",
                schema: "dbo",
                table: "Payments",
                column: "TransferReference",
                unique: true,
                filter: "TransferReference IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Payments_Method",
                schema: "dbo",
                table: "Payments",
                sql: "Method IN ('Cash','BankTransfer')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Payments_PaidAt",
                schema: "dbo",
                table: "Payments",
                sql: "Status <> 'Succeeded' OR (PaidAt IS NOT NULL AND (Method <> 'Cash' OR ReceivedBy IS NOT NULL))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Payments_Provider",
                schema: "dbo",
                table: "Payments",
                sql: "(Method = 'Cash' AND Provider IS NULL AND TransferReference IS NULL AND ExpiresAt IS NULL AND BankCode IS NULL AND BankAccountNumber IS NULL AND BankSubAccount IS NULL AND AccountHolder IS NULL AND FulfillmentSnapshotJson IS NULL AND ProviderTransactionId IS NULL AND IsTest = 0) OR (Method = 'BankTransfer' AND Provider IS NOT NULL AND Provider = 'SePay' AND TransferReference IS NOT NULL AND ExpiresAt IS NOT NULL AND BankCode IS NOT NULL AND BankAccountNumber IS NOT NULL AND AccountHolder IS NOT NULL AND FulfillmentSnapshotJson IS NOT NULL AND ISJSON(FulfillmentSnapshotJson) = 1 AND ReceivedBy IS NULL AND Amount > 0 AND Amount = FLOOR(Amount) AND ExpiresAt > CreatedAt AND (Status <> 'Succeeded' OR ProviderTransactionId IS NOT NULL))");

            migrationBuilder.CreateIndex(
                name: "IX_SePayPaymentEvents_Disposition_ReceivedAt",
                schema: "dbo",
                table: "SePayPaymentEvents",
                columns: EventIndexKey);

            migrationBuilder.CreateIndex(
                name: "IX_SePayPaymentEvents_PaymentId",
                schema: "dbo",
                table: "SePayPaymentEvents",
                column: "PaymentId");
            migrationBuilder.Sql("UPDATE dbo.Settings SET ValueJson = JSON_MODIFY(ValueJson, '$.methods', JSON_QUERY('[\"Cash\",\"BankTransfer\"]')) WHERE Name = 'paymentPolicy';");
        }

        /// <inheritdoc />

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM dbo.Payments WHERE Method = 'BankTransfer') OR EXISTS (SELECT 1 FROM dbo.SePayPaymentEvents) THROW 51000, 'Cannot roll back SePay while financial records exist; reconcile and migrate data explicitly first.', 1;");

            migrationBuilder.Sql("UPDATE dbo.Settings SET ValueJson = JSON_MODIFY(ValueJson, '$.methods', JSON_QUERY('[\"Cash\"]')) WHERE Name = 'paymentPolicy';");

            migrationBuilder.DropTable(
                name: "SePayPaymentEvents",
                schema: "dbo");

            migrationBuilder.DropIndex(
                name: "IX_Payments_IsTest_ProviderTransactionId",
                schema: "dbo",
                table: "Payments");

            migrationBuilder.DropIndex(
                name: "IX_Payments_Method_Status_ExpiresAt",
                schema: "dbo",
                table: "Payments");

            migrationBuilder.DropIndex(
                name: "IX_Payments_TransferReference",
                schema: "dbo",
                table: "Payments");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Payments_Method",
                schema: "dbo",
                table: "Payments");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Payments_PaidAt",
                schema: "dbo",
                table: "Payments");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Payments_Provider",
                schema: "dbo",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "AccountHolder",
                schema: "dbo",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "BankAccountNumber",
                schema: "dbo",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "BankCode",
                schema: "dbo",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "BankSubAccount",
                schema: "dbo",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "ExpiresAt",
                schema: "dbo",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "FulfillmentSnapshotJson",
                schema: "dbo",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "IsTest",
                schema: "dbo",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "Provider",
                schema: "dbo",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "ProviderTransactionId",
                schema: "dbo",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "TransferReference",
                schema: "dbo",
                table: "Payments");

            migrationBuilder.AlterColumn<string>(
                name: "Method",
                schema: "dbo",
                table: "Payments",
                type: "varchar(4)",
                nullable: false,
                defaultValue: "Cash",
                oldClrType: typeof(string),
                oldType: "varchar(20)",
                oldDefaultValue: "Cash");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Payments_Method",
                schema: "dbo",
                table: "Payments",
                sql: "Method = 'Cash'");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Payments_PaidAt",
                schema: "dbo",
                table: "Payments",
                sql: "Status <> 'Succeeded' OR (PaidAt IS NOT NULL AND ReceivedBy IS NOT NULL)");
        }
    }
}
