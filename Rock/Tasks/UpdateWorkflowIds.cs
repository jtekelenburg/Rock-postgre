// <copyright>
// Copyright by the Spark Development Network
//
// Licensed under the Rock Community License (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
// http://www.rockrms.com/license
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
// </copyright>
//
using System.Linq;

using Rock.Configuration;
using Rock.Data;

namespace Rock.Tasks
{
    /// <summary>
    /// Updated the <see cref="Model.Workflow.WorkflowId"/> of all workflows of the specified WorkflowType with the new Prefix.
    /// </summary>
    public sealed class UpdateWorkflowIds : BusStartedTask<UpdateWorkflowIds.Message>
    {
        /// <summary>
        /// Executes this instance.
        /// </summary>
        /// <param name="message"></param>
        public override void Execute( Message message )
        {
            using ( var rockContext = RockApp.Current.CreateRockContext() )
            {
                var isPostgreSql = rockContext.DatabaseEngine == global::Rock.Data.Database.RockDatabaseType.PostgreSql;
                var boundsSql = isPostgreSql
                    ? @"SELECT MAX(""Id"") FROM ""Workflow"" WHERE ""WorkflowTypeId"" = @p0"
                    : "SELECT MAX([Id]) FROM [Workflow] WHERE [WorkflowTypeId] = @p0";
                var maxId = rockContext.Database.SqlQuery<int?>( boundsSql, message.WorkflowTypeId ).SingleOrDefault();
                if ( !maxId.HasValue ) return;

                const int batchSize = 10000;
                var sql = isPostgreSql
                    ? @"UPDATE ""Workflow""
                        SET ""WorkflowId"" = COALESCE( CAST(@p0 AS varchar(10)) || RIGHT('00000' || LEFT(CAST(""WorkflowIdNumber"" AS text), 5), 5), '' )
                        WHERE ""WorkflowTypeId"" = @p1 AND ""Id"" > @p2 AND ""Id"" <= @p3"
                    : @"UPDATE [Workflow]
                        SET [WorkflowId] = COALESCE( CAST(@p0 AS varchar(10)) + RIGHT('00000' + CAST([WorkflowIdNumber] AS varchar(5)), 5), '' )
                        WHERE [WorkflowTypeId] = @p1 AND [Id] > @p2 AND [Id] <= @p3";

                for ( long lower = 0; lower < maxId.Value; lower += batchSize )
                {
                    var upper = (int)System.Math.Min( lower + batchSize, maxId.Value );
                    rockContext.Database.ExecuteSqlCommand( sql,
                        message.Prefix ?? string.Empty, message.WorkflowTypeId, (int)lower, upper );
                }
            }
        }

        /// <summary>
        /// Message that Identifies the updated WorkflowType and the new Prefix.
        /// </summary>
        /// <seealso cref="Rock.Tasks.BusStartedTaskMessage" />
        public sealed class Message : BusStartedTaskMessage
        {
            /// <summary>
            /// Gets or sets the workflow type identifier.
            /// </summary>
            /// <value>
            /// The workflow type identifier.
            /// </value>
            public int WorkflowTypeId { get; set; }

            /// <summary>
            /// Gets or sets the prefix.
            /// </summary>
            /// <value>
            /// The prefix.
            /// </value>
            public string Prefix { get; set; }
        }
    }
}
