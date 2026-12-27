using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MIS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCollectionFinancialTargets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CollectionFinancialTargets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                    PortfolioId = table.Column<Guid>(type: "uuid", nullable: false),
                    PortfolioType = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ReportingPeriod = table.Column<DateOnly>(type: "date", nullable: false),
                    PercentagesJson = table.Column<string>(type: "jsonb", nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Version = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ReviewedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    ReviewedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ApprovedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    ApprovedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ClosedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    ClosedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LastReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CollectionFinancialTargets", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CollectionFinancialTargets_CollectionClientOrganizations_Or~",
                        column: x => x.OrganizationId,
                        principalTable: "CollectionClientOrganizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CollectionFinancialTargets_CollectionPortfolios_PortfolioId~",
                        columns: x => new { x.PortfolioId, x.OrganizationId },
                        principalTable: "CollectionPortfolios",
                        principalColumns: new[] { "Id", "OrganizationId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CollectionFinancialTargets_Users_ApprovedBy",
                        column: x => x.ApprovedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CollectionFinancialTargets_Users_ClosedBy",
                        column: x => x.ClosedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CollectionFinancialTargets_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CollectionFinancialTargets_Users_ReviewedBy",
                        column: x => x.ReviewedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CollectionFinancialTargets_Users_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CollectionFinancialTargetAudits",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ConfigurationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Action = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Version = table.Column<Guid>(type: "uuid", nullable: false),
                    BeforeJson = table.Column<string>(type: "jsonb", nullable: true),
                    AfterJson = table.Column<string>(type: "jsonb", nullable: false),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CollectionFinancialTargetAudits", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CollectionFinancialTargetAudits_CollectionFinancialTargets_~",
                        column: x => x.ConfigurationId,
                        principalTable: "CollectionFinancialTargets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CollectionFinancialTargetAudits_Users_ActorId",
                        column: x => x.ActorId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CollectionFinancialTargetAudits_ActorId",
                table: "CollectionFinancialTargetAudits",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_CollectionFinancialTargetAudits_ConfigurationId_OccurredAt",
                table: "CollectionFinancialTargetAudits",
                columns: new[] { "ConfigurationId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_CollectionFinancialTargets_ApprovedBy",
                table: "CollectionFinancialTargets",
                column: "ApprovedBy");

            migrationBuilder.CreateIndex(
                name: "IX_CollectionFinancialTargets_ClosedBy",
                table: "CollectionFinancialTargets",
                column: "ClosedBy");

            migrationBuilder.CreateIndex(
                name: "IX_CollectionFinancialTargets_CreatedBy",
                table: "CollectionFinancialTargets",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_CollectionFinancialTargets_OrganizationId_PortfolioId_Portf~",
                table: "CollectionFinancialTargets",
                columns: new[] { "OrganizationId", "PortfolioId", "PortfolioType", "ReportingPeriod" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CollectionFinancialTargets_PortfolioId_OrganizationId",
                table: "CollectionFinancialTargets",
                columns: new[] { "PortfolioId", "OrganizationId" });

            migrationBuilder.CreateIndex(
                name: "IX_CollectionFinancialTargets_ReviewedBy",
                table: "CollectionFinancialTargets",
                column: "ReviewedBy");

            migrationBuilder.CreateIndex(
                name: "IX_CollectionFinancialTargets_UpdatedBy",
                table: "CollectionFinancialTargets",
                column: "UpdatedBy");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CollectionFinancialTargetAudits");

            migrationBuilder.DropTable(
                name: "CollectionFinancialTargets");
        }
    }
}
