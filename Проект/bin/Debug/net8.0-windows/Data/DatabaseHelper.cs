using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;

namespace Проект.Data
{
    public class DatabaseHelper
    {
        private readonly string _connectionString;
        public DatabaseHelper()
        {
            // Путь к БД в папке "Мои документы\TutorApp"
            string dbPath = GetDatabasePath();
            _connectionString = $"Data Source={dbPath}";
        }

        public SqliteConnection GetConnection()
        {
            return new SqliteConnection(_connectionString);
        }
        private string GetDatabasePath()
        {
            string dataFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "TutorApp"
            );

            if (!Directory.Exists(dataFolder))
                Directory.CreateDirectory(dataFolder);

            string newPath = Path.Combine(dataFolder, "tutor_app.db");

            // Перенос старой БД из папки с exe
            string oldPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tutor_app.db");
            if (!File.Exists(newPath) && File.Exists(oldPath))
            {
                try
                {
                    File.Copy(oldPath, newPath);
                }
                catch { /* игнорируем ошибку */ }
            }

            return newPath;
        }
        public void InitializeDatabase()
        {
            using var connection = GetConnection();
            connection.Open();

            var cmd = connection.CreateCommand();
            cmd.CommandText = @"
                CREATE TABLE IF NOT EXISTS Students (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    LastName TEXT NOT NULL,
                    FirstName TEXT NOT NULL,
                    MiddleName TEXT,
                    Phone TEXT,
                    Subject TEXT NOT NULL,
                    ClassLevel TEXT,
                    Notes TEXT,
                    CreatedAt TEXT DEFAULT (datetime('now')),
                    UpdatedAt TEXT DEFAULT (datetime('now'))
                );

                CREATE TABLE IF NOT EXISTS Lessons (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    StudentId INTEGER NOT NULL,
                    Subject TEXT NOT NULL,
                    LessonDate TEXT NOT NULL,
                    StartTime TEXT NOT NULL,
                    EndTime TEXT,
                    Status TEXT DEFAULT 'Запланировано',
                    Notes TEXT,
                    CreatedAt TEXT DEFAULT (datetime('now')),
                    UpdatedAt TEXT DEFAULT (datetime('now')),
                    FOREIGN KEY (StudentId) REFERENCES Students(Id) ON DELETE CASCADE
                );

                CREATE INDEX IF NOT EXISTS idx_students_lastname ON Students(LastName);
                CREATE INDEX IF NOT EXISTS idx_students_fullname ON Students(LastName, FirstName, MiddleName);
                CREATE INDEX IF NOT EXISTS idx_lessons_student ON Lessons(StudentId);
                CREATE INDEX IF NOT EXISTS idx_lessons_date ON Lessons(LessonDate);
                CREATE INDEX IF NOT EXISTS idx_lessons_status ON Lessons(Status);
                CREATE UNIQUE INDEX IF NOT EXISTS idx_lessons_unique_time ON Lessons(StudentId, LessonDate, StartTime);";
            cmd.ExecuteNonQuery();
        }

        // ========== СТУДЕНТЫ ==========

        public List<Student> GetAllStudents()
        {
            var list = new List<Student>();
            using var connection = GetConnection();
            connection.Open();
            var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT Id, LastName, FirstName, MiddleName, Phone, Subject, ClassLevel, Notes FROM Students ORDER BY LastName, FirstName";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                list.Add(new Student
                {
                    Id = reader.GetInt32(0),
                    LastName = reader.GetString(1),
                    FirstName = reader.GetString(2),
                    MiddleName = reader.IsDBNull(3) ? null : reader.GetString(3),
                    Phone = reader.IsDBNull(4) ? null : reader.GetString(4),
                    Subject = reader.GetString(5),
                    ClassLevel = reader.IsDBNull(6) ? null : reader.GetString(6),
                    Notes = reader.IsDBNull(7) ? null : reader.GetString(7)
                });
            }
            return list;
        }

        public Student GetStudentById(int id)
        {
            using var connection = GetConnection();
            connection.Open();
            var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT Id, LastName, FirstName, MiddleName, Phone, Subject, ClassLevel, Notes FROM Students WHERE Id = $id";
            cmd.Parameters.AddWithValue("$id", id);
            using var reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                return new Student
                {
                    Id = reader.GetInt32(0),
                    LastName = reader.GetString(1),
                    FirstName = reader.GetString(2),
                    MiddleName = reader.IsDBNull(3) ? null : reader.GetString(3),
                    Phone = reader.IsDBNull(4) ? null : reader.GetString(4),
                    Subject = reader.GetString(5),
                    ClassLevel = reader.IsDBNull(6) ? null : reader.GetString(6),
                    Notes = reader.IsDBNull(7) ? null : reader.GetString(7)
                };
            }
            return null;
        }

        public List<Student> SearchByLastName(string query)
        {
            var list = new List<Student>();
            using var connection = GetConnection();
            connection.Open();

            var cmd = connection.CreateCommand();
            cmd.CommandText = @"
        SELECT Id, LastName, FirstName, MiddleName, Phone, Subject, ClassLevel, Notes 
        FROM Students 
        WHERE LastName LIKE $q 
           OR FirstName LIKE $q 
           OR MiddleName LIKE $q 
           OR Phone LIKE $q 
           OR Subject LIKE $q 
           OR ClassLevel LIKE $q 
           OR Notes LIKE $q
        ORDER BY LastName, FirstName";
            cmd.Parameters.AddWithValue("$q", $"%{query}%");

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                list.Add(new Student
                {
                    Id = reader.GetInt32(0),
                    LastName = reader.GetString(1),
                    FirstName = reader.GetString(2),
                    MiddleName = reader.IsDBNull(3) ? null : reader.GetString(3),
                    Phone = reader.IsDBNull(4) ? null : reader.GetString(4),
                    Subject = reader.GetString(5),
                    ClassLevel = reader.IsDBNull(6) ? null : reader.GetString(6),
                    Notes = reader.IsDBNull(7) ? null : reader.GetString(7)
                });
            }
            return list;
        }
        public List<Student> SearchStudents(string query)
        {
            if (string.IsNullOrWhiteSpace(query))
                return GetAllStudents();

            // Сначала получаем всех учеников
            var allStudents = GetAllStudents();

            // Применяем нечёткий поиск с порогом 50%
            return FuzzySearch.FuzzySearchStudents(allStudents, query, threshold: 50);
        }
        public int AddStudent(string lastName, string firstName, string middleName,
                              string phone, string subject, string classLevel, string notes)
        {
            using var connection = GetConnection();
            connection.Open();
            var cmd = connection.CreateCommand();
            cmd.CommandText = @"
                INSERT INTO Students (LastName, FirstName, MiddleName, Phone, Subject, ClassLevel, Notes)
                VALUES ($ln, $fn, $mn, $ph, $sub, $cl, $nt);
                SELECT last_insert_rowid();";
            cmd.Parameters.AddWithValue("$ln", lastName);
            cmd.Parameters.AddWithValue("$fn", firstName);
            cmd.Parameters.AddWithValue("$mn", middleName);
            cmd.Parameters.AddWithValue("$ph", phone);
            cmd.Parameters.AddWithValue("$sub", subject);
            cmd.Parameters.AddWithValue("$cl", classLevel);
            cmd.Parameters.AddWithValue("$nt", notes);
            return Convert.ToInt32(cmd.ExecuteScalar());
        }

        public void UpdateStudent(int id, string lastName, string firstName, string middleName,
                                  string phone, string subject, string classLevel, string notes)
        {
            using var connection = GetConnection();
            connection.Open();
            var cmd = connection.CreateCommand();
            cmd.CommandText = @"
                UPDATE Students SET LastName=$ln, FirstName=$fn, MiddleName=$mn,
                    Phone=$ph, Subject=$sub, ClassLevel=$cl, Notes=$nt,
                    UpdatedAt=datetime('now') WHERE Id=$id";
            cmd.Parameters.AddWithValue("$id", id);
            cmd.Parameters.AddWithValue("$ln", lastName);
            cmd.Parameters.AddWithValue("$fn", firstName);
            cmd.Parameters.AddWithValue("$mn", middleName);
            cmd.Parameters.AddWithValue("$ph", phone);
            cmd.Parameters.AddWithValue("$sub", subject);
            cmd.Parameters.AddWithValue("$cl", classLevel);
            cmd.Parameters.AddWithValue("$nt", notes);
            cmd.ExecuteNonQuery();
        }

        public void DeleteStudent(int id)
        {
            using var connection = GetConnection();
            connection.Open();
            var cmd = connection.CreateCommand();
            cmd.CommandText = "DELETE FROM Students WHERE Id = $id";
            cmd.Parameters.AddWithValue("$id", id);
            cmd.ExecuteNonQuery();
        }
        // Получить все существующие фамилии
        public List<string> GetExistingLastNames()
        {
            var list = new List<string>();
            using var connection = GetConnection();
            connection.Open();
            var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT DISTINCT LastName FROM Students ORDER BY LastName";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
                list.Add(reader.GetString(0));
            return list;
        }

        // Получить все существующие имена
        public List<string> GetExistingFirstNames()
        {
            var list = new List<string>();
            using var connection = GetConnection();
            connection.Open();
            var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT DISTINCT FirstName FROM Students ORDER BY FirstName";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
                list.Add(reader.GetString(0));
            return list;
        }

        // Получить все существующие предметы
        public List<string> GetExistingSubjects()
        {
            var list = new List<string>();
            using var connection = GetConnection();
            connection.Open();
            var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT DISTINCT Subject FROM Students ORDER BY Subject";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
                list.Add(reader.GetString(0));
            return list;
        }
        // ========== ЗАНЯТИЯ ==========

        public List<Lesson> GetLessonsByStudent(int studentId)
        {
            var list = new List<Lesson>();
            using var connection = GetConnection();
            connection.Open();
            var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT Id, StudentId, Subject, LessonDate, StartTime, EndTime, Status, Notes FROM Lessons WHERE StudentId = $sid ORDER BY LessonDate, StartTime";
            cmd.Parameters.AddWithValue("$sid", studentId);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                list.Add(new Lesson
                {
                    Id = reader.GetInt32(0),
                    StudentId = reader.GetInt32(1),
                    Subject = reader.GetString(2),
                    LessonDate = reader.GetString(3),
                    StartTime = reader.GetString(4),
                    EndTime = reader.IsDBNull(5) ? null : reader.GetString(5),
                    Status = reader.GetString(6),
                    Notes = reader.IsDBNull(7) ? null : reader.GetString(7)
                });
            }
            return list;
        }
        public List<string> GetUniqueSubjects()
        {
            var subjects = new HashSet<string>(); // HashSet автоматически убирает дубликаты

            using var connection = GetConnection();
            connection.Open();

            var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT Subject FROM Students WHERE Subject IS NOT NULL AND Subject != ''";

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                string subjectField = reader.GetString(0);

                // Разбиваем по запятой
                string[] parts = subjectField.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);

                foreach (string part in parts)
                {
                    string trimmed = part.Trim();
                    if (!string.IsNullOrEmpty(trimmed))
                    {
                        subjects.Add(trimmed);
                    }
                }
            }

            // Возвращаем отсортированный список
            return subjects.OrderBy(s => s).ToList();
        }
        public List<Lesson> GetLessonsByPeriod(DateTime from, DateTime to)
        {
            var list = new List<Lesson>();
            using var connection = GetConnection();
            connection.Open();
            var cmd = connection.CreateCommand();
            cmd.CommandText = @"
                SELECT l.Id, l.StudentId, s.LastName, s.FirstName, l.Subject, 
                       l.LessonDate, l.StartTime, l.EndTime, l.Status, l.Notes
                FROM Lessons l
                JOIN Students s ON l.StudentId = s.Id
                WHERE l.LessonDate BETWEEN $from AND $to
                ORDER BY l.LessonDate, l.StartTime";
            cmd.Parameters.AddWithValue("$from", from.ToString("yyyy-MM-dd"));
            cmd.Parameters.AddWithValue("$to", to.ToString("yyyy-MM-dd"));
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                list.Add(new Lesson
                {
                    Id = reader.GetInt32(0),
                    StudentId = reader.GetInt32(1),
                    StudentName = $"{reader.GetString(2)} {reader.GetString(3)}",
                    Subject = reader.GetString(4),
                    LessonDate = reader.GetString(5),
                    StartTime = reader.GetString(6),
                    EndTime = reader.IsDBNull(7) ? null : reader.GetString(7),
                    Status = reader.GetString(8),
                    Notes = reader.IsDBNull(9) ? null : reader.GetString(9)
                });
            }
            return list;
        }
        public List<Lesson> GetLessonsByDate(string date)
        {
            var list = new List<Lesson>();
            using var connection = GetConnection();
            connection.Open();

            var cmd = connection.CreateCommand();
            cmd.CommandText = @"
        SELECT l.Id, l.StudentId, s.LastName, s.FirstName, l.Subject, 
               l.LessonDate, l.StartTime, l.EndTime, l.Status, l.Notes
        FROM Lessons l
        JOIN Students s ON l.StudentId = s.Id
        WHERE l.LessonDate = $date
        ORDER BY l.StartTime";
            cmd.Parameters.AddWithValue("$date", date);

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                list.Add(new Lesson
                {
                    Id = reader.GetInt32(0),
                    StudentId = reader.GetInt32(1),
                    StudentName = $"{reader.GetString(2)} {reader.GetString(3)}",
                    Subject = reader.GetString(4),
                    LessonDate = reader.GetString(5),
                    StartTime = reader.GetString(6),
                    EndTime = reader.IsDBNull(7) ? null : reader.GetString(7),
                    Status = reader.GetString(8),
                    Notes = reader.IsDBNull(9) ? null : reader.GetString(9)
                });
            }
            return list;
        }
        public void UpdateLessonStatus(int id, string status)
        {
            using var connection = GetConnection();
            connection.Open();
            var cmd = connection.CreateCommand();
            cmd.CommandText = "UPDATE Lessons SET Status = $stat, UpdatedAt = datetime('now') WHERE Id = $id";
            cmd.Parameters.AddWithValue("$id", id);
            cmd.Parameters.AddWithValue("$stat", status);
            cmd.ExecuteNonQuery();
        }
        public List<Student> GetUniqueStudents()
        {
            var list = new List<Student>();
            using var connection = GetConnection();
            connection.Open();

            var cmd = connection.CreateCommand();
            cmd.CommandText = @"
        SELECT Id, LastName, FirstName, MiddleName, Phone, Subject, ClassLevel, Notes 
        FROM Students 
        WHERE Id IN (
            SELECT MIN(Id) 
            FROM Students 
            GROUP BY LastName, FirstName, MiddleName
        )
        ORDER BY LastName, FirstName";

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                list.Add(new Student
                {
                    Id = reader.GetInt32(0),
                    LastName = reader.GetString(1),
                    FirstName = reader.GetString(2),
                    MiddleName = reader.IsDBNull(3) ? null : reader.GetString(3),
                    Phone = reader.IsDBNull(4) ? null : reader.GetString(4),
                    Subject = reader.GetString(5),
                    ClassLevel = reader.IsDBNull(6) ? null : reader.GetString(6),
                    Notes = reader.IsDBNull(7) ? null : reader.GetString(7)
                });
            }
            return list;
        }

        public Lesson GetLessonById(int id)
        {
            using var connection = GetConnection();
            connection.Open();
            var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT Id, StudentId, Subject, LessonDate, StartTime, EndTime, Status, Notes FROM Lessons WHERE Id = $id";
            cmd.Parameters.AddWithValue("$id", id);
            using var reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                return new Lesson
                {
                    Id = reader.GetInt32(0),
                    StudentId = reader.GetInt32(1),
                    Subject = reader.GetString(2),
                    LessonDate = reader.GetString(3),
                    StartTime = reader.GetString(4),
                    EndTime = reader.IsDBNull(5) ? null : reader.GetString(5),
                    Status = reader.GetString(6),
                    Notes = reader.IsDBNull(7) ? null : reader.GetString(7)
                };
            }
            return null;
        }

        public int AddLesson(int studentId, string subject, string lessonDate,
                             string startTime, string endTime, string status, string notes)
        {
            using var connection = GetConnection();
            connection.Open();
            var cmd = connection.CreateCommand();
            cmd.CommandText = @"
                INSERT INTO Lessons (StudentId, Subject, LessonDate, StartTime, EndTime, Status, Notes)
                VALUES ($sid, $sub, $ld, $st, $et, $stat, $nt);
                SELECT last_insert_rowid();";
            cmd.Parameters.AddWithValue("$sid", studentId);
            cmd.Parameters.AddWithValue("$sub", subject);
            cmd.Parameters.AddWithValue("$ld", lessonDate);
            cmd.Parameters.AddWithValue("$st", startTime);
            cmd.Parameters.AddWithValue("$et", (object?)endTime ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$stat", status);
            cmd.Parameters.AddWithValue("$nt", notes);
            return Convert.ToInt32(cmd.ExecuteScalar());
        }

        public void UpdateLesson(int id, int studentId, string subject, string lessonDate,
                                 string startTime, string endTime, string status, string notes)
        {
            using var connection = GetConnection();
            connection.Open();
            var cmd = connection.CreateCommand();
            cmd.CommandText = @"
                UPDATE Lessons SET StudentId=$sid, Subject=$sub, LessonDate=$ld,
                    StartTime=$st, EndTime=$et, Status=$stat, Notes=$nt,
                    UpdatedAt=datetime('now') WHERE Id=$id";
            cmd.Parameters.AddWithValue("$id", id);
            cmd.Parameters.AddWithValue("$sid", studentId);
            cmd.Parameters.AddWithValue("$sub", subject);
            cmd.Parameters.AddWithValue("$ld", lessonDate);
            cmd.Parameters.AddWithValue("$st", startTime);
            cmd.Parameters.AddWithValue("$et", (object?)endTime ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$stat", status);
            cmd.Parameters.AddWithValue("$nt", notes);
            cmd.ExecuteNonQuery();
        }
        public bool IsLessonTimeOverlapping(string lessonDate, string startTime, string endTime, int excludeLessonId = 0)
        {
            using var connection = GetConnection();
            connection.Open();

            var cmd = connection.CreateCommand();
            // Убрали условие StudentId = $sid — теперь проверяем ВСЕ занятия
            cmd.CommandText = @"
        SELECT COUNT(*) FROM Lessons 
        WHERE LessonDate = $date 
          AND Id <> $excludeId
          AND StartTime < $endTime
          AND (EndTime > $startTime OR EndTime IS NULL)";

            cmd.Parameters.AddWithValue("$date", lessonDate);
            cmd.Parameters.AddWithValue("$startTime", startTime);
            cmd.Parameters.AddWithValue("$endTime", endTime);
            cmd.Parameters.AddWithValue("$excludeId", excludeLessonId);

            return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
        }
        public void DeleteLesson(int id)
        {
            using var connection = GetConnection();
            connection.Open();
            var cmd = connection.CreateCommand();
            cmd.CommandText = "DELETE FROM Lessons WHERE Id = $id";
            cmd.Parameters.AddWithValue("$id", id);
            cmd.ExecuteNonQuery();
        }
        // Сводка: количество занятий и часов за период
        public (int count, double hours) GetSummary(int studentId, DateTime from, DateTime to)
        {
            using var connection = GetConnection();
            connection.Open();
            var cmd = connection.CreateCommand();
            cmd.CommandText = @"
                SELECT COUNT(*) as cnt,
                       COALESCE(SUM(
                           (CAST(substr(EndTime,1,2) AS INTEGER) * 60 + CAST(substr(EndTime,4,2) AS INTEGER)) -
                           (CAST(substr(StartTime,1,2) AS INTEGER) * 60 + CAST(substr(StartTime,4,2) AS INTEGER))
                       ), 0) as total_minutes
                FROM Lessons
                WHERE StudentId = $sid AND LessonDate BETWEEN $from AND $to AND Status = 'Проведено'";
            cmd.Parameters.AddWithValue("$sid", studentId);
            cmd.Parameters.AddWithValue("$from", from.ToString("yyyy-MM-dd"));
            cmd.Parameters.AddWithValue("$to", to.ToString("yyyy-MM-dd"));
            using var reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                int count = reader.GetInt32(0);
                double minutes = reader.GetDouble(1);
                return (count, minutes / 60);
            }
            return (0, 0);
        }
        // ========== СВОДКА ==========
        public class SummaryData
        {
            public int TotalLessons { get; set; }
            public double TotalHours { get; set; }
            public int TotalMissed { get; set; }
            public string ActiveDay { get; set; } = "—";
            public int ActiveDayCount { get; set; }
            public List<StudentStat> StudentStats { get; set; } = new List<StudentStat>();
        }

        public class StudentStat
        {
            public int Id { get; set; }
            public string Name { get; set; }
            public int Done { get; set; }
            public int Missed { get; set; }
            public double Hours { get; set; }
        }

        public SummaryData GetSummaryData(DateTime from, DateTime to)
        {
            var result = new SummaryData();
            using var connection = GetConnection();
            connection.Open();

            // 1. Общая статистика (занятия, часы, пропуски)
            var cmdGeneral = connection.CreateCommand();
            cmdGeneral.CommandText = @"
                SELECT 
                    SUM(CASE WHEN Status = 'Проведено' THEN 1 ELSE 0 END) as DoneCount,
                    SUM(CASE WHEN Status = 'Проведено' AND EndTime IS NOT NULL THEN 
                        (CAST(substr(EndTime,1,2) AS INTEGER) * 60 + CAST(substr(EndTime,4,2) AS INTEGER)) -
                        (CAST(substr(StartTime,1,2) AS INTEGER) * 60 + CAST(substr(StartTime,4,2) AS INTEGER))
                        ELSE 0 END) as TotalMinutes,
                    SUM(CASE WHEN Status IN ('Отменено', 'Перенесено') THEN 1 ELSE 0 END) as MissedCount
                FROM Lessons
                WHERE LessonDate BETWEEN $from AND $to";

            cmdGeneral.Parameters.AddWithValue("$from", from.ToString("yyyy-MM-dd"));
            cmdGeneral.Parameters.AddWithValue("$to", to.ToString("yyyy-MM-dd"));

            using (var reader = cmdGeneral.ExecuteReader())
            {
                if (reader.Read())
                {
                    result.TotalLessons = reader.IsDBNull(0) ? 0 : reader.GetInt32(0);
                    double totalMinutes = reader.IsDBNull(1) ? 0 : reader.GetDouble(1);
                    result.TotalHours = Math.Round(totalMinutes / 60.0, 1);
                    result.TotalMissed = reader.IsDBNull(2) ? 0 : reader.GetInt32(2);
                }
            }

            // 2. Активный день недели
            var cmdActiveDay = connection.CreateCommand();
            cmdActiveDay.CommandText = @"
                SELECT strftime('%w', LessonDate) as DayOfWeek, COUNT(*) as Cnt
                FROM Lessons
                WHERE LessonDate BETWEEN $from AND $to AND Status = 'Проведено'
                GROUP BY DayOfWeek
                ORDER BY Cnt DESC
                LIMIT 1";
            cmdActiveDay.Parameters.AddWithValue("$from", from.ToString("yyyy-MM-dd"));
            cmdActiveDay.Parameters.AddWithValue("$to", to.ToString("yyyy-MM-dd"));

            using (var reader = cmdActiveDay.ExecuteReader())
            {
                if (reader.Read())
                {
                    string[] days = { "Воскресенье", "Понедельник", "Вторник", "Среда", "Четверг", "Пятница", "Суббота" };
                    int dayIndex = int.Parse(reader.GetString(0)); // SQLite возвращает 0 для Вс, 1 для Пн...
                    result.ActiveDay = days[dayIndex];
                    result.ActiveDayCount = reader.GetInt32(1);
                }
            }

            // 3. Детализация по ученикам
            var cmdStudents = connection.CreateCommand();
            cmdStudents.CommandText = @"
                SELECT s.Id, s.LastName, s.FirstName, s.MiddleName,
                       SUM(CASE WHEN l.Status = 'Проведено' THEN 1 ELSE 0 END) as Done,
                       SUM(CASE WHEN l.Status IN ('Отменено', 'Перенесено') THEN 1 ELSE 0 END) as Missed,
                       SUM(CASE WHEN l.Status = 'Проведено' AND l.EndTime IS NOT NULL THEN 
                           (CAST(substr(l.EndTime,1,2) AS INTEGER) * 60 + CAST(substr(l.EndTime,4,2) AS INTEGER)) -
                           (CAST(substr(l.StartTime,1,2) AS INTEGER) * 60 + CAST(substr(l.StartTime,4,2) AS INTEGER))
                           ELSE 0 END) as Minutes
                FROM Students s
                JOIN Lessons l ON s.Id = l.StudentId
                WHERE l.LessonDate BETWEEN $from AND $to
                GROUP BY s.Id
                ORDER BY Done DESC";
            cmdStudents.Parameters.AddWithValue("$from", from.ToString("yyyy-MM-dd"));
            cmdStudents.Parameters.AddWithValue("$to", to.ToString("yyyy-MM-dd"));

            using (var reader = cmdStudents.ExecuteReader())
            {
                while (reader.Read())
                {
                    // Читаем ФИО (индексы сдвинулись на 1, так как Id теперь на 0 позиции)
                    string fio = $"{reader.GetString(1)} {reader.GetString(2)}";
                    if (!reader.IsDBNull(3)) fio += $" {reader.GetString(3)}";

                    result.StudentStats.Add(new StudentStat
                    {
                        Id = reader.GetInt32(0),                     // <-- ID теперь первый
                        Name = fio,
                        Done = reader.GetInt32(4),                   // <-- Проведено теперь 4-й
                        Missed = reader.GetInt32(5),                 // <-- Пропущено теперь 5-й
                        Hours = Math.Round(reader.GetDouble(6) / 60.0, 1) // <-- Минуты теперь 6-й
                    });
                }
            }

            return result;
        }
        // Получить дату самого первого занятия в базе
        public DateTime GetFirstLessonDate()
        {
            using var connection = GetConnection();
            connection.Open();
            var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT MIN(LessonDate) FROM Lessons";

            var result = cmd.ExecuteScalar();

            // Если база пуста, возвращаем сегодняшнюю дату
            if (result == null || result == DBNull.Value)
                return DateTime.Today;

            if (DateTime.TryParse(result.ToString(), out DateTime firstDate))
                return firstDate;

            return DateTime.Today;
        }
    }

    public class Student
    {
        public int Id { get; set; }
        public string LastName { get; set; }
        public string FirstName { get; set; }
        public string MiddleName { get; set; }
        public string Phone { get; set; }
        public string Subject { get; set; }
        public string ClassLevel { get; set; }
        public string Notes { get; set; }

        public string FullName =>
            $"{LastName} {FirstName}{(string.IsNullOrEmpty(MiddleName) ? "" : " " + MiddleName)}".Trim();
    }

    public class Lesson
    {
        public int Id { get; set; }
        public int StudentId { get; set; }
        public string StudentName { get; set; }
        public string Subject { get; set; }
        public string LessonDate { get; set; }
        public string StartTime { get; set; }
        public string EndTime { get; set; }
        public string Status { get; set; }
        public string Notes { get; set; }
    }


}