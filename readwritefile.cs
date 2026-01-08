using Oracle.ManagedDataAccess.Client;
using System;
using System.IO;
using System.Text;
using System.Collections.Generic;

namespace ReadWriteSqlFile
{
    class Program
    {
        static void Main(string[] args)
        {
            string connStr =
                "User Id=YOUR_USER;" +
                "Password=YOUR_PASSWORD;" +
                "Data Source=(DESCRIPTION=" +
                "(ADDRESS=(PROTOCOL=TCP)(HOST=edwpro)(PORT=1521))" +
                "(CONNECT_DATA=(SERVICE_NAME=YOUR_SERVICE)))";

            string scriptsFolder = @"E:\Project Docs\MX462-PD\scripts";
            string logDir = @"E:\Project Docs\MX462-PD\log";

            ExecuteScriptsFromFolder(connStr, scriptsFolder, logDir);

            Console.WriteLine("Execution completed. Check logs.");
            Console.ReadLine();
        }

        // ================= RUN ALL FILES =================
        static void ExecuteScriptsFromFolder(
            string connStr,
            string scriptsFolder,
            string logDir)
        {
            Directory.CreateDirectory(logDir);

            string[] scriptFiles = Directory.GetFiles(scriptsFolder, "*.sql");
            Array.Sort(scriptFiles);

            foreach (string scriptPath in scriptFiles)
            {
                Console.WriteLine($"Running: {Path.GetFileName(scriptPath)}");
                ExecuteSingleScript(connStr, scriptPath, logDir);
            }
        }

        // ================= RUN SINGLE FILE =================
        static void ExecuteSingleScript(
            string connStr,
            string scriptFile,
            string logDir)
        {
            string baseName = Path.GetFileNameWithoutExtension(scriptFile);
            string time = DateTime.Now.ToString("yyyyMMdd_HHmmss");

            string successLog = Path.Combine(logDir, $"{baseName}_{time}_SUCCESS.log");
            string errorLog = Path.Combine(logDir, $"{baseName}_{time}_ERROR.log");

            var cleanedLines = ReadSqlWithoutComments(scriptFile);

            StringBuilder block = new StringBuilder();
            int startLine = 1;

            using (OracleConnection conn = new OracleConnection(connStr))
            {
                conn.Open();

                using (StreamWriter sLog = new StreamWriter(successLog))
                using (StreamWriter eLog = new StreamWriter(errorLog))
                {
                    for (int i = 0; i < cleanedLines.Count; i++)
                    {
                        string line = cleanedLines[i];

                        if (block.Length == 0)
                            startLine = i + 1;

                        // End of PL/SQL block
                        if (line == "/")
                        {
                            ExecuteBlock(conn, block.ToString(), sLog, eLog, startLine);
                            block.Clear();
                            continue;
                        }

                        block.AppendLine(line);

                        // End of normal SQL
                        if (line.EndsWith(";"))
                        {
                            ExecuteBlock(conn, block.ToString(), sLog, eLog, startLine);
                            block.Clear();
                        }
                    }
                }
            }
        }

        // ================= EXECUTE BLOCK =================
        static void ExecuteBlock(
            OracleConnection conn,
            string sql,
            StreamWriter sLog,
            StreamWriter eLog,
            int startLine)
        {
            try
            {
                using (OracleCommand cmd = conn.CreateCommand())
                {
                    cmd.CommandText = sql.TrimEnd(';');
                    cmd.CommandType = System.Data.CommandType.Text;
                    cmd.ExecuteNonQuery();
                }

                sLog.WriteLine($"[{DateTime.Now}] SUCCESS (Line {startLine})");
                sLog.WriteLine(sql);
                sLog.WriteLine("------------------------------------------------");
            }
            catch (Exception ex)
            {
                eLog.WriteLine($"[{DateTime.Now}] ERROR (Line {startLine})");
                eLog.WriteLine(sql);
                eLog.WriteLine(ex.Message);
                eLog.WriteLine("------------------------------------------------");
            }
        }

        // ================= COMMENT HANDLER =================
        static List<string> ReadSqlWithoutComments(string file)
        {
            var result = new List<string>();
            bool inBlockComment = false;

            foreach (string raw in File.ReadAllLines(file))
            {
                string line = raw.Trim();

                if (line.StartsWith("/*"))
                {
                    inBlockComment = true;
                    continue;
                }

                if (inBlockComment)
                {
                    if (line.EndsWith("*/"))
                        inBlockComment = false;
                    continue;
                }

                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("--"))
                    continue;

                int idx = line.IndexOf("--");
                if (idx > 0)
                    line = line.Substring(0, idx).Trim();

                if (!string.IsNullOrWhiteSpace(line))
                    result.Add(line);
            }

            return result;
        }
    }
}
