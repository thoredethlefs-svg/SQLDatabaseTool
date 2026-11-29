using Microsoft.Data.SqlClient;
using System.Data;

namespace SqlManipulationClasses
    {

    public class CRUD
        {
        private readonly SQLPersonalConnection connection;
        public CRUD(SQLPersonalConnection connection)
            {
            this.connection = connection;
            }


        //Read all table names from the database
        public List<(string Schema, string TableName)> readAllTableNames()
            {
            /* Declare a new variable that will hold a reference to a sqlConnectionReturnedValue object of type SqlConnection.
				 * Assign it the value returned by the CreateConnection method of the connection object.
				 */
            using SqlConnection sqlConnectionReturnedValue = connection.CreateConnection();
            string query = @"
						   SELECT TABLE_SCHEMA, TABLE_NAME
						   FROM INFORMATION_SCHEMA.TABLES
						   WHERE TABLE_TYPE = 'BASE TABLE';"
                           ;

            //create a new SqlCommand object by passing the query and the
            //sqlConnectionReturnedValue as parameters to the constructor of the SqlCommand class
            using SqlCommand command = new SqlCommand(query, sqlConnectionReturnedValue);
            sqlConnectionReturnedValue.Open();

            // Using SqlDataReader, the MS type, create a reader object that contains a reference to what the command returns.
            using SqlDataReader reader = command.ExecuteReader();

            //create a new list object containing strings by the name tableNames inside readAllTableNames
            List<(string Schema, string TableName)> tables = new List<(string Schema, string TableName)>();
            while (reader.Read())
                {
                string Schema = reader.GetString(0);
                string TableName = reader.GetString(1);

                tables.Add((Schema, TableName));
                }

            return tables;
            }

        //Read all column names from a specific table in the database
        public List<string> readAllColumnNames(string Schema, string TableName)
            {
            List<(string Schema, string TableName)> validTables = readAllTableNames();
            List<string> columnNames = new List<string>();

            if (!validTables.Contains((Schema, TableName)))
                {
                throw new ArgumentException("Table name not valid.");
                }

            using SqlConnection sqlConnectionReturnedValue = connection.CreateConnection();

            string query = @"
						   SELECT COLUMN_NAME
                           FROM INFORMATION_SCHEMA.COLUMNS
                           WHERE TABLE_SCHEMA = @schema
                           AND TABLE_NAME = @tableName
                           ORDER BY ORDINAL_POSITION;"
                           ;

            using SqlCommand command = new SqlCommand(query, sqlConnectionReturnedValue);

            command.Parameters.AddWithValue("@schema", Schema);
            command.Parameters.AddWithValue("@tableName", TableName);

            sqlConnectionReturnedValue.Open();

            using SqlDataReader reader = command.ExecuteReader();

            while (reader.Read())
                {
                string ColumnName = reader.GetString(0);
                columnNames.Add(ColumnName);
                }

            return columnNames;

            }


        //Select SQL query
        public DataTable read(string Schema, string TableName)
            {
            List<(string Schema, string TableName)> validTables = readAllTableNames();

            using SqlConnection sqlConnectionReturnedValue = connection.CreateConnection();
            DataTable tableData = new DataTable();

            if (!validTables.Contains((Schema, TableName)))
                {
                throw new ArgumentException("Table name not valid.");
                }

            string schema = Schema.Replace("]", "]]");
            string tableName = TableName.Replace("]", "]]");

            string query = $@"
							SELECT *
							FROM [{schema}].[{tableName}];
							";

            using SqlCommand command = new SqlCommand(query, sqlConnectionReturnedValue);
            sqlConnectionReturnedValue.Open();

            using SqlDataReader reader = command.ExecuteReader();
            tableData.Load(reader);

            return tableData;
            }

        //Create Table SQL Query
        //public int createTable()

        //Insert SQL query

        // A dictionary allows references by key (an associated value), rather than by index like a list,
        // so it is more flexible and allows references by name instead of by index.
        //object? allows to have null values, so it is more flexible and allows to have null values in the dictionary
        public int insertInto(string Schema, string TableName, Dictionary<string, object?> values)
            {

            if (values.Count == 0)
                {
                throw new ArgumentException("No values provided for insertion.");
                }

            List<string> columnNames = new List<string>(values.Keys);
            List<object?> columnValues = new List<object?>(values.Values);
            List<string> parameterNames = new List<string>();
            List<string> validColumns = readAllColumnNames(Schema, TableName);

            using SqlConnection sqlConnectionReturnedValue = connection.CreateConnection();
            string parameter = "@p0";

            foreach (var entry in values)
                {
                parameterNames.Add(parameter);
                parameter = $"@p{parameterNames.Count}";
                }

            string valueList = string.Join(", ", parameterNames);

            foreach (string columnName in columnNames)
                {
                //!validColumns ! changes it to the opposite, so this says if it is not the same as validColumns
                if (!validColumns.Contains(columnName))
                    {
                    throw new ArgumentException($"Column name '{columnName}' not valid for table '{TableName}'.");
                    }
                }

            string schema = Schema.Replace("]", "]]");
            string tableName = TableName.Replace("]", "]]");
            // Select() goes through each column name, escapes any ] by replacing it with ]],
            // and surrounds the name with [ ]. string.Join() then combines all column
            // names into one comma separated string for the SQL INSERT statement.
            // c is just a placeholder name for each column name in the list. it could also jsut be called columnName.
            string columnListEscaped = string.Join(", ", columnNames.Select(c => $"[{c.Replace("]", "]]")}]"));

            string query = $@"
							INSERT INTO [{schema}].[{tableName}]
							({columnListEscaped})
							VALUES
							({valueList})
                            ;"
                            ;

            using SqlCommand command = new SqlCommand(query, sqlConnectionReturnedValue);

            for (int i = 0; i < parameterNames.Count; i++)
                {
                // ?? uses the actual value if it exists; otherwise, it uses DBNull.Value. It replaces an if-else statement and is a null-coalescing operator.
                // Check whether the value is null. If it is not null, use the actual value; if it is null, use DBNull.Value.
                command.Parameters.AddWithValue(parameterNames[i], columnValues[i] ?? DBNull.Value);
                // DBNull.Value ensures that if a value is NULL, the database understands it in SQL because SQL does not understand C# null.
                }

            sqlConnectionReturnedValue.Open();

            int affectedRows = command.ExecuteNonQuery();
            return affectedRows;


            }

        //Update SQL query

        public int update(string Schema, string TableName, Dictionary<string, object?> values, Dictionary<string, object?> whereConditions)
            {
            if (values.Count == 0)
                {
                throw new ArgumentException("No values provided for updating.");
                }
            if (whereConditions.Count == 0)
                {
                throw new ArgumentException("No WHERE values are provided.");
                }

            // Retrieve the column names that actually exist in the selected SQL Server table.
            // readAllColumnNames() also checks whether the specified Schema and TableName exist.
            // Therefore, we do not need to repeat the schema and table validation in this method.
            List<string> validColumns = readAllColumnNames(Schema, TableName);

            List<object?> setValues = new List<object?>(values.Values);
            List<object?> whereValues = new List<object?>(whereConditions.Values);

            List<string> setColumns = new List<string>();
            List<string> whereColumns = new List<string>();

            // Check whether each column name supplied in the values dictionary exists in the selected table.
            foreach (string columnName in values.Keys)
                {
                // If a supplied column name is not found in validColumns, throw an exception identifying the invalid column and table.
                if (!validColumns.Contains(columnName))
                    {
                    throw new ArgumentException($"Column name '{columnName}' not valid for table '{TableName}'.");
                    }
                }

            // Perform the same column-name validation for the whereConditions dictionary, which identifies the records to update.
            foreach (string columnName in whereConditions.Keys)
                {
                if (!validColumns.Contains(columnName))
                    {
                    throw new ArgumentException($"Column name '{columnName}' not valid for table '{TableName}'.");
                    }
                }

            string schema = Schema.Replace("]", "]]");
            string tableName = TableName.Replace("]", "]]");

            foreach (string columnName in values.Keys)
                {
                // Replaces any ] inside the column name with ]] so SQL Server
                // treats it as part of the name instead of the end of the identifier.
                string escapedColumnName = columnName.Replace("]", "]]");
                // Creates a parameter name using string interpolation ($).
                // @set is the parameter prefix, and setColumns.Count provides its number.
                // Each iteration generates a new name: @set0, @set1, @set2, etc.
                string parameterName = $"@set{setColumns.Count}";
                // Adds the escaped column name and its SQL parameter name
                // as one string in setColumns, e.g. "[CustomerName] = @set0".
                setColumns.Add($"[{escapedColumnName}] = {parameterName}");
                }

            foreach (string columnName in whereConditions.Keys)
                {
                string escapedColumnName = columnName.Replace("]", "]]");

                if (whereConditions[columnName] is null)
                    {
                    whereColumns.Add($"[{escapedColumnName}] IS NULL");
                    }
                else
                    {
                    string parameterName = $"@where{whereColumns.Count}";
                    whereColumns.Add($"[{escapedColumnName}] = {parameterName}");
                    }
                }

            //.Join() checks how many strings have been addded to the list,
            // and joins them with a comma or an AND respectively,
            // to create a single string for the SQL query
            string setClause = string.Join(", ", setColumns);
            string whereClause = string.Join(" AND ", whereColumns);

            string query = $@"
							UPDATE [{schema}].[{tableName}]
							SET {setClause}
							WHERE {whereClause}
                            ;"
                            ;
            //this generates
            //UPDATE [dbo].[Customers]
            //SET[CustomerName] = @set0
            //WHERE[CustomerID] = @where0;

            using SqlConnection sqlConnectionReturnedValue = connection.CreateConnection();
            using SqlCommand command = new SqlCommand(query, sqlConnectionReturnedValue);

            string parameter;

            for (int i = 0; i < setColumns.Count; i++)
                {
                command.Parameters.AddWithValue(parameter = $"@set{i}", setValues[i] ?? DBNull.Value);
                }

            for (int i = 0; i < whereColumns.Count; i++)
                {
                if (whereValues[i] is not null)
                    {
                    command.Parameters.AddWithValue(parameter = $"@where{i}", whereValues[i]);
                    }
                }

            sqlConnectionReturnedValue.Open();

            int affectedRows = command.ExecuteNonQuery();
            return affectedRows;
            }

        //Delete SQL query

        public int delete(string Schema, string TableName, Dictionary<string, object?> whereConditions)
            {

            if (whereConditions.Count == 0)
                {
                throw new ArgumentException("No WHERE values are provided, query Rejected.");
                }

            List<string> validColumns = readAllColumnNames(Schema, TableName);

            List<object?> whereValues = new List<object?>(whereConditions.Values);
            List<string> whereColumns = new List<string>();

            foreach (string columnName in whereConditions.Keys)
                {
                if (!validColumns.Contains(columnName))
                    {
                    throw new ArgumentException($"Column name '{columnName}' not valid for table '{TableName}'.");
                    }
                }

            string schema = Schema.Replace("]", "]]");
            string tableName = TableName.Replace("]", "]]");

            foreach (string columnName in whereConditions.Keys)
                {
                string escapedColumnName = columnName.Replace("]", "]]");

                if (whereConditions[columnName] is null)
                    {
                    whereColumns.Add($"[{escapedColumnName}] IS NULL");
                    }
                else
                    {
                    string parameterName = $"@where{whereColumns.Count}";
                    whereColumns.Add($"[{escapedColumnName}] = {parameterName}");
                    }
                }

            string whereClause = string.Join(" AND ", whereColumns);

            string query = $@"
							DELETE FROM [{schema}].[{tableName}]
							WHERE {whereClause}
                            ;"
                            ;

            using SqlConnection sqlConnectionReturnedValue = connection.CreateConnection();
            using SqlCommand command = new SqlCommand(query, sqlConnectionReturnedValue);

            string parameter;

            for (int i = 0; i < whereColumns.Count; i++)
                {
                if (whereValues[i] is not null)
                    {
                    command.Parameters.AddWithValue(parameter = $"@where{i}", whereValues[i]);
                    }
                }


            sqlConnectionReturnedValue.Open();

            int affectedRows = command.ExecuteNonQuery();
            return affectedRows;

            }
        }
    }


