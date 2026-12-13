using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kotoba.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddKnowledgeProvenance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "content_hash",
                table: "ai_knowledge_documents",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "fetched_at",
                table: "ai_knowledge_documents",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "origin",
                table: "ai_knowledge_documents",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "source_url",
                table: "ai_knowledge_documents",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ux_ai_knowledge_content_hash",
                table: "ai_knowledge_documents",
                column: "content_hash",
                unique: true,
                filter: "content_hash IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_ai_knowledge_hash",
                table: "ai_knowledge_documents",
                sql: "content_hash IS NULL OR length(content_hash) = 64");

            migrationBuilder.AddCheckConstraint(
                name: "ck_ai_knowledge_origin",
                table: "ai_knowledge_documents",
                sql: "origin IN ('Manual', 'Resource', 'Web', 'YouTube')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_ai_knowledge_content_hash",
                table: "ai_knowledge_documents");

            migrationBuilder.DropCheckConstraint(
                name: "ck_ai_knowledge_hash",
                table: "ai_knowledge_documents");

            migrationBuilder.DropCheckConstraint(
                name: "ck_ai_knowledge_origin",
                table: "ai_knowledge_documents");

            migrationBuilder.DropColumn(
                name: "content_hash",
                table: "ai_knowledge_documents");

            migrationBuilder.DropColumn(
                name: "fetched_at",
                table: "ai_knowledge_documents");

            migrationBuilder.DropColumn(
                name: "origin",
                table: "ai_knowledge_documents");

            migrationBuilder.DropColumn(
                name: "source_url",
                table: "ai_knowledge_documents");
        }
    }
}
