using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace CmsEdu.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261202154500_AddClassroomPracticeRubric")]
public class AddClassroomPracticeRubric : Migration
{
    private const string RubricIndex = "IX_AssessmentRubric_ClassId_LessonCloId_UsesHomework";

    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>("IsArchived", "AssessmentRubric", nullable: false, defaultValue: false);
        migrationBuilder.DropIndex(RubricIndex, "AssessmentRubric");
        migrationBuilder.CreateIndex(RubricIndex, "AssessmentRubric",
            new[] { "ClassId", "LessonCloId", "UsesHomework" }, unique: true,
            filter: "[LessonCloId] IS NOT NULL AND [IsArchived] = 0");

        // Keep stored score arrays paired with their original definitions.
        migrationBuilder.Sql("""
            UPDATE AssessmentRubric SET IsArchived = 1 WHERE UsesHomework = 0;

            DECLARE @practice nvarchar(max) = N'{
                "Name":"Thực hành tại lớp","Weight":10,"Clo":"THUC-HANH-TAI-LOP",
                "Description":"Vận dụng nội dung bài học vào hoạt động thực hành tại lớp.",
                "MucDanhGia":["Chưa hoàn thành hoạt động thực hành.","Thực hiện được một phần khi có hướng dẫn.",
                    "Hoàn thành nhiệm vụ thực hành cơ bản.","Hoàn thành đúng và giải thích được cách làm.",
                    "Vận dụng chủ động và giải thích rõ kết quả."],
                "NumericScore":false,"FixedCriterion":true
            }';
            INSERT INTO AssessmentRubric (ClassId, Name, DefinitionJson, UsesHomework, IsArchived)
            SELECT rubric.ClassId, rubric.Name,
                JSON_MODIFY(CONCAT('[', updated.Criteria, ']'), 'append $', JSON_QUERY(@practice)), 0, 0
            FROM AssessmentRubric rubric
            CROSS APPLY (
                SELECT STRING_AGG(CONVERT(nvarchar(max), CASE
                    WHEN JSON_VALUE(criterion.value, '$.Clo') IN ('THAI-DO', 'KY-NANG')
                        AND JSON_VALUE(criterion.value, '$.FixedCriterion') = 'true'
                    THEN JSON_MODIFY(criterion.value, '$.Weight', 10)
                    ELSE criterion.value END), ',') WITHIN GROUP (ORDER BY CONVERT(int, criterion.[key])) AS Criteria
                FROM OPENJSON(rubric.DefinitionJson) criterion
            ) updated
            WHERE rubric.IsArchived = 1 AND rubric.LessonCloId IS NULL AND updated.Criteria IS NOT NULL;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(RubricIndex, "AssessmentRubric");
        migrationBuilder.Sql("""
            UPDATE activeRubric SET LessonCloId = NULL
            FROM AssessmentRubric activeRubric
            JOIN AssessmentRubric archivedRubric ON archivedRubric.ClassId = activeRubric.ClassId
                AND archivedRubric.LessonCloId = activeRubric.LessonCloId
                AND archivedRubric.UsesHomework = activeRubric.UsesHomework
            WHERE activeRubric.IsArchived = 0 AND archivedRubric.IsArchived = 1;
            """);
        migrationBuilder.DropColumn("IsArchived", "AssessmentRubric");
        migrationBuilder.CreateIndex(RubricIndex, "AssessmentRubric",
            new[] { "ClassId", "LessonCloId", "UsesHomework" }, unique: true,
            filter: "[LessonCloId] IS NOT NULL");
    }
}
