using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CmsEdu.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CenterClosuresAndHomeworkPolicy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AssessmentRubric_ClassId_LessonCloId",
                table: "AssessmentRubric");

            migrationBuilder.AddColumn<bool>(
                name: "UsesHomework",
                table: "AssessmentRubric",
                type: "bit",
                nullable: false,
                defaultValue: true);

            // Prepare current copies of manual rubrics while retaining historical rubric IDs.
            migrationBuilder.Sql("""
                INSERT INTO AssessmentRubric (ClassId, Name, DefinitionJson, UsesHomework)
                SELECT rubric.ClassId, rubric.Name, CONCAT('[', updated.Criteria, ']'), 0
                FROM AssessmentRubric rubric
                JOIN Classes class ON class.Id = rubric.ClassId
                JOIN Levels level ON level.Id = class.LevelId
                JOIN Courses course ON course.Id = level.CourseId
                CROSS APPLY (
                    SELECT STRING_AGG(CONVERT(nvarchar(max),
                        CASE WHEN JSON_VALUE(criterion.value, '$.Clo') IN ('THAI-DO', 'KY-NANG')
                                  AND JSON_VALUE(criterion.value, '$.FixedCriterion') = 'true'
                            THEN JSON_MODIFY(criterion.value, '$.Weight', 15)
                            ELSE criterion.value END), ',') WITHIN GROUP (ORDER BY CONVERT(int, criterion.[key])) AS Criteria,
                        COUNT(*) AS CriterionCount
                    FROM OPENJSON(rubric.DefinitionJson) criterion
                    WHERE JSON_VALUE(criterion.value, '$.Clo') <> 'SACH-BAI-TAP'
                       OR JSON_VALUE(criterion.value, '$.FixedCriterion') <> 'true'
                ) updated
                WHERE rubric.LessonCloId IS NULL AND UPPER(LTRIM(RTRIM(course.Code))) NOT IN ('IG', 'BH')
                    AND updated.CriterionCount > 0;
                """);

            migrationBuilder.CreateTable(
                name: "CenterClosures",
                columns: table => new
                {
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ResumeDate = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CenterClosures", x => x.StartDate);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AssessmentRubric_ClassId_LessonCloId_UsesHomework",
                table: "AssessmentRubric",
                columns: new[] { "ClassId", "LessonCloId", "UsesHomework" },
                unique: true,
                filter: "[LessonCloId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CenterClosures");

            migrationBuilder.DropIndex(
                name: "IX_AssessmentRubric_ClassId_LessonCloId_UsesHomework",
                table: "AssessmentRubric");

            migrationBuilder.DropColumn(
                name: "UsesHomework",
                table: "AssessmentRubric");

            migrationBuilder.CreateIndex(
                name: "IX_AssessmentRubric_ClassId_LessonCloId",
                table: "AssessmentRubric",
                columns: new[] { "ClassId", "LessonCloId" },
                unique: true,
                filter: "[LessonCloId] IS NOT NULL");
        }
    }
}
