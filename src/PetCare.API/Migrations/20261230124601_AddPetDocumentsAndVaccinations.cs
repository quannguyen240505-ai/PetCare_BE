using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PetCare.API.Migrations
{
    /// <inheritdoc />
    public partial class AddPetDocumentsAndVaccinations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PetVaccinations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VaccineName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    AdministeredOn = table.Column<DateOnly>(type: "date", nullable: false),
                    NextDueOn = table.Column<DateOnly>(type: "date", nullable: true),
                    Provider = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PetVaccinations", x => x.Id);
                    table.UniqueConstraint("AK_PetVaccinations_PetId_Id", x => new { x.PetId, x.Id });
                    table.CheckConstraint("CK_PetVaccinations_NextDueOn", "[NextDueOn] IS NULL OR [NextDueOn] > [AdministeredOn]");
                    table.ForeignKey(
                        name: "FK_PetVaccinations_Pets_PetId",
                        column: x => x.PetId,
                        principalTable: "Pets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PetDocuments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VaccinationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Title = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Kind = table.Column<string>(type: "varchar(24)", unicode: false, maxLength: 24, nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    ContentType = table.Column<string>(type: "varchar(24)", unicode: false, maxLength: 24, nullable: false),
                    SizeBytes = table.Column<int>(type: "int", nullable: false),
                    UploadedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PetDocuments", x => x.Id);
                    table.CheckConstraint("CK_PetDocuments_ContentType", "[ContentType] IN ('application/pdf','image/webp')");
                    table.CheckConstraint("CK_PetDocuments_Kind", "[Kind] IN ('VaccinationCertificate','HealthRecord','Other')");
                    table.CheckConstraint("CK_PetDocuments_Size", "[SizeBytes] BETWEEN 1 AND 5242880");
                    table.CheckConstraint("CK_PetDocuments_VaccinationKind", "[VaccinationId] IS NULL OR [Kind] = 'VaccinationCertificate'");
                    table.ForeignKey(
                        name: "FK_PetDocuments_PetVaccinations_PetId_VaccinationId",
                        columns: x => new { x.PetId, x.VaccinationId },
                        principalTable: "PetVaccinations",
                        principalColumns: new[] { "PetId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PetDocuments_Pets_PetId",
                        column: x => x.PetId,
                        principalTable: "Pets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PetDocumentContents",
                columns: table => new
                {
                    PetDocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Bytes = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PetDocumentContents", x => x.PetDocumentId);
                    table.CheckConstraint("CK_PetDocumentContents_Size", "DATALENGTH([Bytes]) BETWEEN 1 AND 5242880");
                    table.ForeignKey(
                        name: "FK_PetDocumentContents_PetDocuments_PetDocumentId",
                        column: x => x.PetDocumentId,
                        principalTable: "PetDocuments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PetDocuments_PetId_UploadedAt",
                table: "PetDocuments",
                columns: new[] { "PetId", "UploadedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PetDocuments_PetId_VaccinationId",
                table: "PetDocuments",
                columns: new[] { "PetId", "VaccinationId" });

            migrationBuilder.CreateIndex(
                name: "IX_PetVaccinations_PetId_AdministeredOn",
                table: "PetVaccinations",
                columns: new[] { "PetId", "AdministeredOn" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PetDocumentContents");

            migrationBuilder.DropTable(
                name: "PetDocuments");

            migrationBuilder.DropTable(
                name: "PetVaccinations");
        }
    }
}
