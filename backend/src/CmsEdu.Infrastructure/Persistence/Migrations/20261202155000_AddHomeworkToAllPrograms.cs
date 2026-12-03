using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace CmsEdu.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261202155000_AddHomeworkToAllPrograms")]
public class AddHomeworkToAllPrograms : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""
            DECLARE @homework nvarchar(max) = N'{"Name":"Bài tập về nhà","Weight":10,"Clo":"SACH-BAI-TAP",
                "Description":"Điểm bài tập về nhà trên thang 10.","MucDanhGia":null,"NumericScore":true,"FixedCriterion":true}';

            INSERT INTO AssessmentRubric (ClassId, Name, DefinitionJson, UsesHomework, IsArchived)
            SELECT DISTINCT source.ClassId, source.Name,
                JSON_MODIFY(CONCAT('[', scoring.Criteria, ']'), 'append $', JSON_QUERY(@homework)), 1, 0
            FROM AssessmentRubric source
            CROSS APPLY (
                SELECT STRING_AGG(CONVERT(nvarchar(max), item.value), ',')
                    WITHIN GROUP (ORDER BY CONVERT(int, item.[key])) AS Criteria
                FROM OPENJSON(source.DefinitionJson) item
                WHERE JSON_VALUE(item.value, '$.Clo') <> 'THUC-HANH-TAI-LOP'
                    OR JSON_VALUE(item.value, '$.FixedCriterion') <> 'true'
            ) scoring
            WHERE source.LessonCloId IS NULL AND source.IsArchived = 0
                AND source.UsesHomework = 0 AND scoring.Criteria IS NOT NULL
                AND NOT EXISTS (
                    SELECT 1 FROM AssessmentRubric currentRubric
                    WHERE currentRubric.LessonCloId IS NULL AND currentRubric.IsArchived = 0
                        AND currentRubric.UsesHomework = 1
                        AND currentRubric.ClassId = source.ClassId AND currentRubric.Name = source.Name
                        AND NOT EXISTS (
                            SELECT item.[key], item.value FROM OPENJSON(source.DefinitionJson) item
                            WHERE JSON_VALUE(item.value, '$.FixedCriterion') = 'false'
                            EXCEPT
                            SELECT item.[key], item.value FROM OPENJSON(currentRubric.DefinitionJson) item
                            WHERE JSON_VALUE(item.value, '$.FixedCriterion') = 'false'
                        )
                        AND NOT EXISTS (
                            SELECT item.[key], item.value FROM OPENJSON(currentRubric.DefinitionJson) item
                            WHERE JSON_VALUE(item.value, '$.FixedCriterion') = 'false'
                            EXCEPT
                            SELECT item.[key], item.value FROM OPENJSON(source.DefinitionJson) item
                            WHERE JSON_VALUE(item.value, '$.FixedCriterion') = 'false'
                        )
                );
            """);

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Preserve copied rubrics because assessments may now reference them.
    }
}
