using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations;

// Adds core academic disciplines (2026-11-30) so university partners like
// Tecnológico de Monterrey can classify courses by school/subject — the
// existing Subject catalog only covered corporate/business-training topics.
public partial class AddAcademicSubjects : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DECLARE @subjects TABLE (Code nvarchar(100), Name nvarchar(200), Description nvarchar(2000), SubjectId uniqueidentifier);

            INSERT INTO @subjects (Code, Name, Description, SubjectId) VALUES
                ('fisica', 'Physics', 'Classical mechanics, electromagnetism, thermodynamics and modern physics.', 'a0000000-0000-0000-0000-000000000014'),
                ('quimica', 'Chemistry', 'General, organic and inorganic chemistry, reactions and lab practice.', 'a0000000-0000-0000-0000-000000000015'),
                ('biologia', 'Biology', 'Cell biology, genetics, ecology and living systems.', 'a0000000-0000-0000-0000-000000000016'),
                ('psicologia', 'Psychology', 'Human behavior, cognition, development and mental processes.', 'a0000000-0000-0000-0000-000000000017'),
                ('filosofia', 'Philosophy', 'Ethics, logic, epistemology and philosophical reasoning.', 'a0000000-0000-0000-0000-000000000018'),
                ('economia', 'Economics', 'Micro and macroeconomics, markets, trade and economic policy.', 'a0000000-0000-0000-0000-000000000019'),
                ('ciencias-sociales', 'Social Sciences', 'Sociology, anthropology and the study of human society.', 'a0000000-0000-0000-0000-00000000001a'),
                ('ciencias-politicas', 'Political Science and Government', 'Political systems, public policy, government and international relations.', 'a0000000-0000-0000-0000-00000000001b'),
                ('arquitectura', 'Architecture', 'Architectural design, urban planning and the built environment.', 'a0000000-0000-0000-0000-00000000001c'),
                ('medicina', 'Medicine and Health Sciences', 'Clinical medicine, anatomy, physiology and health sciences.', 'a0000000-0000-0000-0000-00000000001d'),
                ('comunicacion', 'Communication', 'Media, journalism, public relations and communication theory.', 'a0000000-0000-0000-0000-00000000001e'),
                ('ciencias-computacion', 'Computer Science', 'Algorithms, data structures, software engineering and computing theory.', 'a0000000-0000-0000-0000-00000000001f'),
                ('literatura', 'Literature', 'Literary analysis, writing and world literature.', 'a0000000-0000-0000-0000-000000000020'),
                ('derecho', 'Law', 'Legal theory, constitutional law and the practice of law.', 'a0000000-0000-0000-0000-000000000021');

            INSERT INTO dbo.Subject (SubjectId, Code, Name, Description, CreatedDate)
            SELECT s.SubjectId, s.Code, s.Name, s.Description, SYSUTCDATETIME()
            FROM @subjects s
            WHERE NOT EXISTS (SELECT 1 FROM dbo.Subject existing WHERE existing.Code = s.Code);

            INSERT INTO dbo.SubjectTranslation (SubjectId, LanguageCode, Name, Description, CreatedDate, UpdatedDate)
            SELECT sub.SubjectId, 'en', s.Name, s.Description, SYSUTCDATETIME(), SYSUTCDATETIME()
            FROM @subjects s
            JOIN dbo.Subject sub ON sub.Code = s.Code
            WHERE NOT EXISTS (
                SELECT 1 FROM dbo.SubjectTranslation existing
                WHERE existing.SubjectId = sub.SubjectId AND existing.LanguageCode = 'en'
            );

            INSERT INTO dbo.SubjectTranslation (SubjectId, LanguageCode, Name, Description, CreatedDate, UpdatedDate)
            SELECT sub.SubjectId, 'es',
                CASE s.Code
                    WHEN 'fisica' THEN 'Física'
                    WHEN 'quimica' THEN 'Química'
                    WHEN 'biologia' THEN 'Biología'
                    WHEN 'psicologia' THEN 'Psicología'
                    WHEN 'filosofia' THEN 'Filosofía'
                    WHEN 'economia' THEN 'Economía'
                    WHEN 'ciencias-sociales' THEN 'Ciencias Sociales'
                    WHEN 'ciencias-politicas' THEN 'Ciencias Políticas y Gobierno'
                    WHEN 'arquitectura' THEN 'Arquitectura'
                    WHEN 'medicina' THEN 'Medicina y Ciencias de la Salud'
                    WHEN 'comunicacion' THEN 'Comunicación'
                    WHEN 'ciencias-computacion' THEN 'Ciencias de la Computación'
                    WHEN 'literatura' THEN 'Literatura'
                    WHEN 'derecho' THEN 'Derecho'
                END,
                CASE s.Code
                    WHEN 'fisica' THEN 'Mecánica clásica, electromagnetismo, termodinámica y física moderna.'
                    WHEN 'quimica' THEN 'Química general, orgánica e inorgánica, reacciones y práctica de laboratorio.'
                    WHEN 'biologia' THEN 'Biología celular, genética, ecología y sistemas vivos.'
                    WHEN 'psicologia' THEN 'Comportamiento humano, cognición, desarrollo y procesos mentales.'
                    WHEN 'filosofia' THEN 'Ética, lógica, epistemología y razonamiento filosófico.'
                    WHEN 'economia' THEN 'Microeconomía, macroeconomía, mercados, comercio y política económica.'
                    WHEN 'ciencias-sociales' THEN 'Sociología, antropología y el estudio de la sociedad humana.'
                    WHEN 'ciencias-politicas' THEN 'Sistemas políticos, políticas públicas, gobierno y relaciones internacionales.'
                    WHEN 'arquitectura' THEN 'Diseño arquitectónico, planeación urbana y el entorno construido.'
                    WHEN 'medicina' THEN 'Medicina clínica, anatomía, fisiología y ciencias de la salud.'
                    WHEN 'comunicacion' THEN 'Medios, periodismo, relaciones públicas y teoría de la comunicación.'
                    WHEN 'ciencias-computacion' THEN 'Algoritmos, estructuras de datos, ingeniería de software y teoría de la computación.'
                    WHEN 'literatura' THEN 'Análisis literario, escritura y literatura universal.'
                    WHEN 'derecho' THEN 'Teoría jurídica, derecho constitucional y práctica del derecho.'
                END,
                SYSUTCDATETIME(), SYSUTCDATETIME()
            FROM @subjects s
            JOIN dbo.Subject sub ON sub.Code = s.Code
            WHERE NOT EXISTS (
                SELECT 1 FROM dbo.SubjectTranslation existing
                WHERE existing.SubjectId = sub.SubjectId AND existing.LanguageCode = 'es'
            );
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DELETE FROM dbo.SubjectTranslation
            WHERE SubjectId IN (
                SELECT SubjectId FROM dbo.Subject
                WHERE Code IN ('fisica', 'quimica', 'biologia', 'psicologia', 'filosofia', 'economia', 'ciencias-sociales', 'ciencias-politicas', 'arquitectura', 'medicina', 'comunicacion', 'ciencias-computacion', 'literatura', 'derecho')
            );

            DELETE FROM dbo.Subject
            WHERE Code IN ('fisica', 'quimica', 'biologia', 'psicologia', 'filosofia', 'economia', 'ciencias-sociales', 'ciencias-politicas', 'arquitectura', 'medicina', 'comunicacion', 'ciencias-computacion', 'literatura', 'derecho');
            """);
    }
}
