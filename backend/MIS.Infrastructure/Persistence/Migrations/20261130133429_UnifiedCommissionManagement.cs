using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace MIS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UnifiedCommissionManagement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<decimal>(
                name: "RateApplied",
                table: "AccountingSupervisorCommissions",
                type: "numeric(10,5)",
                precision: 10,
                scale: 5,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(9,4)",
                oldPrecision: 9,
                oldScale: 4);

            migrationBuilder.AlterColumn<decimal>(
                name: "Percentage",
                table: "AccountingCommissionRules",
                type: "numeric(10,5)",
                precision: 10,
                scale: 5,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric(9,4)",
                oldPrecision: 9,
                oldScale: 4,
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "RateApplied",
                table: "AccountingCollectorCommissions",
                type: "numeric(10,5)",
                precision: 10,
                scale: 5,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(9,4)",
                oldPrecision: 9,
                oldScale: 4);

            migrationBuilder.AddColumn<string>(
                name: "AdvanceClassification",
                table: "AccountingBookEntries",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CommissionRateVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FamilyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    Kind = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    BankId = table.Column<Guid>(type: "uuid", nullable: true),
                    Bucket = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Company = table.Column<decimal>(type: "numeric(10,5)", precision: 10, scale: 5, nullable: false),
                    Collector = table.Column<decimal>(type: "numeric(10,5)", precision: 10, scale: 5, nullable: false),
                    Supervisor = table.Column<decimal>(type: "numeric(10,5)", precision: 10, scale: 5, nullable: false),
                    Owner = table.Column<decimal>(type: "numeric(10,5)", precision: 10, scale: 5, nullable: false),
                    Manager = table.Column<decimal>(type: "numeric(10,5)", precision: 10, scale: 5, nullable: false),
                    FlatTarget = table.Column<decimal>(type: "numeric(10,5)", precision: 10, scale: 5, nullable: true),
                    Tax = table.Column<decimal>(type: "numeric(10,5)", precision: 10, scale: 5, nullable: false),
                    From = table.Column<DateOnly>(type: "date", nullable: false),
                    To = table.Column<DateOnly>(type: "date", nullable: true),
                    Active = table.Column<bool>(type: "boolean", nullable: false),
                    Superseded = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommissionRateVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CommissionRateVersions_CollectionClientOrganizations_BankId",
                        column: x => x.BankId,
                        principalTable: "CollectionClientOrganizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CommissionRecipients",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BankId = table.Column<Guid>(type: "uuid", nullable: false),
                    CollectorUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                    Category = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    From = table.Column<DateOnly>(type: "date", nullable: false),
                    To = table.Column<DateOnly>(type: "date", nullable: true),
                    Active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommissionRecipients", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CommissionRecipients_CollectionClientOrganizations_BankId",
                        column: x => x.BankId,
                        principalTable: "CollectionClientOrganizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CommissionRecipients_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CommissionRecipients_Users_CollectorUserId",
                        column: x => x.CollectorUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CommissionRecords",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                    BankId = table.Column<Guid>(type: "uuid", nullable: false),
                    EmployeeName = table.Column<string>(type: "text", nullable: false),
                    EmployeeCode = table.Column<string>(type: "text", nullable: false),
                    JobTitle = table.Column<string>(type: "text", nullable: false),
                    BankName = table.Column<string>(type: "text", nullable: false),
                    Category = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Year = table.Column<int>(type: "integer", nullable: false),
                    Month = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    SnapshotJson = table.Column<string>(type: "jsonb", nullable: false),
                    CollectionAmount = table.Column<decimal>(type: "numeric(20,6)", precision: 20, scale: 6, nullable: false),
                    Gross = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Bonus = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Advances = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Deduction = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxRate = table.Column<decimal>(type: "numeric(10,5)", precision: 10, scale: 5, nullable: false),
                    Tax = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Net = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    CreatedById = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    PaidOn = table.Column<DateOnly>(type: "date", nullable: true),
                    JournalId = table.Column<Guid>(type: "uuid", nullable: true),
                    ImportKey = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Revision = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommissionRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CommissionRecords_CollectionClientOrganizations_BankId",
                        column: x => x.BankId,
                        principalTable: "CollectionClientOrganizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CommissionRecords_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CommissionRecords_journal_entries_JournalId",
                        column: x => x.JournalId,
                        principalSchema: "finance",
                        principalTable: "journal_entries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CommissionAdvanceUses",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RecordId = table.Column<Guid>(type: "uuid", nullable: false),
                    AdvanceId = table.Column<Guid>(type: "uuid", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommissionAdvanceUses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CommissionAdvanceUses_AccountingBookEntries_AdvanceId",
                        column: x => x.AdvanceId,
                        principalTable: "AccountingBookEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CommissionAdvanceUses_CommissionRecords_RecordId",
                        column: x => x.RecordId,
                        principalTable: "CommissionRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CommissionSourceUses",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RecordId = table.Column<Guid>(type: "uuid", nullable: false),
                    PaymentId = table.Column<Guid>(type: "uuid", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                    Category = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Year = table.Column<int>(type: "integer", nullable: false),
                    Month = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommissionSourceUses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CommissionSourceUses_CollectionPayments_PaymentId",
                        column: x => x.PaymentId,
                        principalTable: "CollectionPayments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CommissionSourceUses_CommissionRecords_RecordId",
                        column: x => x.RecordId,
                        principalTable: "CommissionRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "CommissionRateVersions",
                columns: new[] { "Id", "Active", "BankId", "Bucket", "Collector", "Company", "FamilyId", "FlatTarget", "From", "Kind", "Manager", "Owner", "Superseded", "Supervisor", "Tax", "To", "Version" },
                values: new object[,]
                {
                    { new Guid("c0000000-0000-0000-0000-000000000001"), true, null, "", 0.25m, 1.0m, new Guid("c0000000-0000-0000-0000-000000000001"), null, new DateOnly(2000, 1, 1), "DISTRIBUTION", 0.03125m, 0.0625m, false, 0.125m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000002"), true, null, "", 0.25m, 2.0m, new Guid("c0000000-0000-0000-0000-000000000002"), null, new DateOnly(2000, 1, 1), "DISTRIBUTION", 0.03125m, 0.0625m, false, 0.125m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000003"), true, null, "", 0.5m, 3.0m, new Guid("c0000000-0000-0000-0000-000000000003"), null, new DateOnly(2000, 1, 1), "DISTRIBUTION", 0.0625m, 0.125m, false, 0.25m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000004"), true, null, "", 0.5m, 4.0m, new Guid("c0000000-0000-0000-0000-000000000004"), null, new DateOnly(2000, 1, 1), "DISTRIBUTION", 0.0625m, 0.125m, false, 0.25m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000005"), true, null, "", 0.75m, 5.0m, new Guid("c0000000-0000-0000-0000-000000000005"), null, new DateOnly(2000, 1, 1), "DISTRIBUTION", 0.125m, 0.25m, false, 0.375m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000006"), true, null, "", 0.75m, 6.0m, new Guid("c0000000-0000-0000-0000-000000000006"), null, new DateOnly(2000, 1, 1), "DISTRIBUTION", 0.09375m, 0.1875m, false, 0.375m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000007"), true, null, "", 1.0m, 7.0m, new Guid("c0000000-0000-0000-0000-000000000007"), null, new DateOnly(2000, 1, 1), "DISTRIBUTION", 0.125m, 0.25m, false, 0.5m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000008"), true, null, "", 1.25m, 8.0m, new Guid("c0000000-0000-0000-0000-000000000008"), null, new DateOnly(2000, 1, 1), "DISTRIBUTION", 0.15625m, 0.3125m, false, 0.625m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000009"), true, null, "", 1.5m, 9.0m, new Guid("c0000000-0000-0000-0000-000000000009"), null, new DateOnly(2000, 1, 1), "DISTRIBUTION", 0.1875m, 0.375m, false, 0.75m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000010"), true, null, "", 1.5m, 10.0m, new Guid("c0000000-0000-0000-0000-000000000010"), null, new DateOnly(2000, 1, 1), "DISTRIBUTION", 0.1875m, 0.375m, false, 0.75m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000011"), true, null, "", 1.75m, 11.0m, new Guid("c0000000-0000-0000-0000-000000000011"), null, new DateOnly(2000, 1, 1), "DISTRIBUTION", 0.21875m, 0.4375m, false, 0.875m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000012"), true, null, "", 2.0m, 12.0m, new Guid("c0000000-0000-0000-0000-000000000012"), null, new DateOnly(2000, 1, 1), "DISTRIBUTION", 0.25m, 0.5m, false, 1.0m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000013"), true, null, "", 2.0m, 13.0m, new Guid("c0000000-0000-0000-0000-000000000013"), null, new DateOnly(2000, 1, 1), "DISTRIBUTION", 0.25m, 0.5m, false, 1.0m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000014"), true, null, "", 2.25m, 14.0m, new Guid("c0000000-0000-0000-0000-000000000014"), null, new DateOnly(2000, 1, 1), "DISTRIBUTION", 0.28125m, 0.5625m, false, 1.125m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000015"), true, null, "", 2.5m, 15.0m, new Guid("c0000000-0000-0000-0000-000000000015"), null, new DateOnly(2000, 1, 1), "DISTRIBUTION", 0.3125m, 0.625m, false, 1.25m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000016"), true, null, "", 2.75m, 16.0m, new Guid("c0000000-0000-0000-0000-000000000016"), null, new DateOnly(2000, 1, 1), "DISTRIBUTION", 0.34375m, 0.6875m, false, 1.375m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000017"), true, null, "", 3.0m, 17.0m, new Guid("c0000000-0000-0000-0000-000000000017"), null, new DateOnly(2000, 1, 1), "DISTRIBUTION", 0.375m, 0.75m, false, 1.5m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000018"), true, null, "", 3.25m, 18.0m, new Guid("c0000000-0000-0000-0000-000000000018"), null, new DateOnly(2000, 1, 1), "DISTRIBUTION", 0.40625m, 0.8125m, false, 1.625m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000019"), true, null, "", 3.25m, 19.0m, new Guid("c0000000-0000-0000-0000-000000000019"), null, new DateOnly(2000, 1, 1), "DISTRIBUTION", 0.40625m, 0.8125m, false, 1.625m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000020"), true, null, "", 3.5m, 20.0m, new Guid("c0000000-0000-0000-0000-000000000020"), null, new DateOnly(2000, 1, 1), "DISTRIBUTION", 0.4375m, 0.875m, false, 1.75m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000021"), true, null, "", 3.75m, 21.0m, new Guid("c0000000-0000-0000-0000-000000000021"), null, new DateOnly(2000, 1, 1), "DISTRIBUTION", 0.46875m, 0.9375m, false, 1.875m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000022"), true, null, "", 3.75m, 22.0m, new Guid("c0000000-0000-0000-0000-000000000022"), null, new DateOnly(2000, 1, 1), "DISTRIBUTION", 0.46875m, 0.9375m, false, 1.875m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000023"), true, null, "", 4.0m, 23.0m, new Guid("c0000000-0000-0000-0000-000000000023"), null, new DateOnly(2000, 1, 1), "DISTRIBUTION", 0.5m, 1.0m, false, 2.0m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000024"), true, null, "", 4.0m, 24.0m, new Guid("c0000000-0000-0000-0000-000000000024"), null, new DateOnly(2000, 1, 1), "DISTRIBUTION", 0.5m, 1.0m, false, 2.0m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000025"), true, null, "", 4.5m, 25.0m, new Guid("c0000000-0000-0000-0000-000000000025"), null, new DateOnly(2000, 1, 1), "DISTRIBUTION", 0.5625m, 1.125m, false, 2.25m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000026"), true, null, "", 4.5m, 26.0m, new Guid("c0000000-0000-0000-0000-000000000026"), null, new DateOnly(2000, 1, 1), "DISTRIBUTION", 0.5625m, 1.125m, false, 2.25m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000027"), true, null, "", 5.5m, 27.0m, new Guid("c0000000-0000-0000-0000-000000000027"), null, new DateOnly(2000, 1, 1), "DISTRIBUTION", 0.6875m, 1.375m, false, 2.75m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000028"), true, null, "", 5.5m, 28.0m, new Guid("c0000000-0000-0000-0000-000000000028"), null, new DateOnly(2000, 1, 1), "DISTRIBUTION", 0.6875m, 1.375m, false, 2.75m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000029"), true, null, "", 5.5m, 29.0m, new Guid("c0000000-0000-0000-0000-000000000029"), null, new DateOnly(2000, 1, 1), "DISTRIBUTION", 0.6875m, 1.375m, false, 2.75m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000030"), true, null, "", 5.75m, 30.0m, new Guid("c0000000-0000-0000-0000-000000000030"), null, new DateOnly(2000, 1, 1), "DISTRIBUTION", 0.71875m, 1.4375m, false, 2.875m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000031"), true, null, "BKT 1", 0m, 12.0m, new Guid("c0000000-0000-0000-0000-000000000031"), 10.0m, new DateOnly(2000, 1, 1), "BANK", 0m, 0m, false, 0m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000032"), true, null, "BKT 2", 0m, 15.0m, new Guid("c0000000-0000-0000-0000-000000000032"), 11.0m, new DateOnly(2000, 1, 1), "BANK", 0m, 0m, false, 0m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000033"), true, null, "BKT 3", 0m, 17.0m, new Guid("c0000000-0000-0000-0000-000000000033"), 13.0m, new DateOnly(2000, 1, 1), "BANK", 0m, 0m, false, 0m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000034"), true, null, "BKT 4", 0m, 20.0m, new Guid("c0000000-0000-0000-0000-000000000034"), 16.0m, new DateOnly(2000, 1, 1), "BANK", 0m, 0m, false, 0m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000035"), true, null, "BKT 5", 0m, 23.0m, new Guid("c0000000-0000-0000-0000-000000000035"), 19.0m, new DateOnly(2000, 1, 1), "BANK", 0m, 0m, false, 0m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000036"), true, null, "BKT MORE", 0m, 27.0m, new Guid("c0000000-0000-0000-0000-000000000036"), 23.0m, new DateOnly(2000, 1, 1), "BANK", 0m, 0m, false, 0m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000037"), true, null, "W.OFF", 0m, 40.0m, new Guid("c0000000-0000-0000-0000-000000000037"), null, new DateOnly(2000, 1, 1), "BANK", 0m, 0m, false, 0m, 2m, null, 1 },
                    { new Guid("c0000000-0000-0000-0000-000000000038"), true, null, "", 0m, 0m, new Guid("c0000000-0000-0000-0000-000000000038"), null, new DateOnly(2000, 1, 1), "TAX", 0m, 0m, false, 0m, 2m, null, 1 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_CommissionAdvanceUses_AdvanceId",
                table: "CommissionAdvanceUses",
                column: "AdvanceId");

            migrationBuilder.CreateIndex(
                name: "IX_CommissionAdvanceUses_RecordId_AdvanceId",
                table: "CommissionAdvanceUses",
                columns: new[] { "RecordId", "AdvanceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CommissionRateVersions_BankId",
                table: "CommissionRateVersions",
                column: "BankId");

            migrationBuilder.CreateIndex(
                name: "IX_CommissionRateVersions_FamilyId_Version",
                table: "CommissionRateVersions",
                columns: new[] { "FamilyId", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CommissionRecipients_BankId",
                table: "CommissionRecipients",
                column: "BankId");

            migrationBuilder.CreateIndex(
                name: "IX_CommissionRecipients_CollectorUserId",
                table: "CommissionRecipients",
                column: "CollectorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CommissionRecipients_EmployeeId",
                table: "CommissionRecipients",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_CommissionRecords_BankId",
                table: "CommissionRecords",
                column: "BankId");

            migrationBuilder.CreateIndex(
                name: "IX_CommissionRecords_EmployeeId_BankId_Category_Year_Month",
                table: "CommissionRecords",
                columns: new[] { "EmployeeId", "BankId", "Category", "Year", "Month" },
                unique: true,
                filter: "\"Status\" <> 'CANCELLED'");

            migrationBuilder.CreateIndex(
                name: "IX_CommissionRecords_ImportKey",
                table: "CommissionRecords",
                column: "ImportKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CommissionRecords_JournalId",
                table: "CommissionRecords",
                column: "JournalId");

            migrationBuilder.CreateIndex(
                name: "IX_CommissionRecords_RequestId",
                table: "CommissionRecords",
                column: "RequestId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CommissionSourceUses_PaymentId_EmployeeId_Category_Year_Mon~",
                table: "CommissionSourceUses",
                columns: new[] { "PaymentId", "EmployeeId", "Category", "Year", "Month" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CommissionSourceUses_RecordId",
                table: "CommissionSourceUses",
                column: "RecordId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CommissionAdvanceUses");

            migrationBuilder.DropTable(
                name: "CommissionRateVersions");

            migrationBuilder.DropTable(
                name: "CommissionRecipients");

            migrationBuilder.DropTable(
                name: "CommissionSourceUses");

            migrationBuilder.DropTable(
                name: "CommissionRecords");

            migrationBuilder.DropColumn(
                name: "AdvanceClassification",
                table: "AccountingBookEntries");

            migrationBuilder.AlterColumn<decimal>(
                name: "RateApplied",
                table: "AccountingSupervisorCommissions",
                type: "numeric(9,4)",
                precision: 9,
                scale: 4,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(10,5)",
                oldPrecision: 10,
                oldScale: 5);

            migrationBuilder.AlterColumn<decimal>(
                name: "Percentage",
                table: "AccountingCommissionRules",
                type: "numeric(9,4)",
                precision: 9,
                scale: 4,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric(10,5)",
                oldPrecision: 10,
                oldScale: 5,
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "RateApplied",
                table: "AccountingCollectorCommissions",
                type: "numeric(9,4)",
                precision: 9,
                scale: 4,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(10,5)",
                oldPrecision: 10,
                oldScale: 5);
        }
    }
}
