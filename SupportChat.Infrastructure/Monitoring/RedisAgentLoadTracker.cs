using StackExchange.Redis;
using SupportChat.Application.Abstractions.Monitoring;
using SupportChat.Domain.Entities;
using static SupportChat.Domain.Enums;

namespace SupportChat.Infrastructure.Monitoring
{
	public sealed class RedisAgentLoadTracker : IAgentLoadTracker
	{
		private readonly IConnectionMultiplexer _mux;
		private readonly IDatabase _db;

		// schema keys
		private const string AgentsSetKey = "agent:ids"; // set of all agent ids (GUID strings)

		public RedisAgentLoadTracker(IConnectionMultiplexer mux)
		{
			_mux = mux;
			_db = mux.GetDatabase();
		}

		private static string Key(Guid id) => $"agent:load:{id}";

		public void InitAgents(IEnumerable<Agent> agents)
		{
			// Use a single connection and pipeline ops
			var batch = _db.CreateBatch();
			foreach (var a in agents)
			{
				// add id to set
				batch.SetAddAsync(AgentsSetKey, a.Id.ToString());

				// prime the per-agent hash
				var hash = new HashEntry[]
				{
				new("agentId", a.Id.ToString()),
				new("name", a.Name),
				new("level", (int)a.Level),          // store numeric for sorting
                //new("accepting", a.AcceptingNew ? 1 : 0),
				new("assigned", 0),                  // start at 0
                new("max", a.MaxConcurrent)
				};
				batch.HashSetAsync(Key(a.Id), hash);
			}
			batch.Execute();
		}

		public void SetAccepting(Guid agentId, bool accepting)
			=> _db.HashSet(Key(agentId), "accepting", accepting ? 1 : 0);

		public void Inc(Guid agentId)
			=> _db.HashIncrement(Key(agentId), "assigned", 1);

		public void Dec(Guid agentId)
		{
			// clamp to >= 0 using Lua to be safe under concurrency
			// if assigned > 0 then assigned = assigned - 1 end; return assigned
			const string script = @"
            local v = redis.call('HGET', KEYS[1], 'assigned')
            if (not v) then
              redis.call('HSET', KEYS[1], 'assigned', 0)
              return 0
            end
            local n = tonumber(v)
            if n > 0 then
              n = n - 1
              redis.call('HSET', KEYS[1], 'assigned', n)
            end
            return n
        ";
			_db.ScriptEvaluate(script, keys: new RedisKey[] { Key(agentId) });
		}

		public IReadOnlyList<AgentLoad> Snapshot()
		{
			// Fetch all agent ids, then pipeline HGETALL for each
			var server = _mux.GetServer(_mux.GetEndPoints().First());
			// Prefer SMEMBERS over KEYS; ids set is small and explicit
			var ids = _db.SetMembers(AgentsSetKey).Select(x => x.ToString()).ToArray();
			if (ids.Length == 0) return [];

			var tasks = new Task<HashEntry[]>[ids.Length];
			for (int i = 0; i < ids.Length; i++)
				tasks[i] = _db.HashGetAllAsync(Key(Guid.Parse(ids[i])));

			Task.WaitAll(tasks);

			var list = new List<AgentLoad>(ids.Length);
			foreach (var t in tasks)
			{
				var map = t.Result.ToDictionary(e => (string)e.Name!, e => e.Value);
				var id = Guid.Parse(map["agentId"]);
				var name = (string)map["name"];
				var level = (Seniority)(int)map["level"];
				//var accepting = (int)map["accepting"] == 1;
				var assigned = (int)map["assigned"];
				var max = (int)map["max"];
				list.Add(new AgentLoad(id, name, level, assigned, max));
			}

			// Stable sort by level then name
			return list.OrderBy(a => a.Level).ThenBy(a => a.Name).ToList();
		}

		public int TotalAssigned()
		{
			// reuse Snapshot
			return Snapshot().Sum(a => a.Assigned);
		}
	}
}