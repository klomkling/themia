using Microsoft.AspNetCore.Mvc;
using Quartz;
using Themia.Quartz;
using Themia.Quartz.Dashboard.Helpers;
using Themia.Quartz.Dashboard.Models;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

namespace Themia.Quartz.Dashboard.Controllers
{
    public class SchedulerController : PageControllerBase
    {
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var histStore = Scheduler.Context.GetExecutionHistoryStore();
            var metadata = await Scheduler.GetMetadata();
            var isShutdown = metadata.Status == SchedulerStatus.Shutdown;
            IReadOnlyCollection<JobKey> jobKeys = null;
            IReadOnlyCollection<TriggerKey> triggerKeys = null;
            if (!isShutdown)
            {
                try
                {
                    jobKeys = await Scheduler.GetJobKeys(GroupMatcher<JobKey>.AnyGroup());
                    triggerKeys = await Scheduler.GetTriggerKeys(GroupMatcher<TriggerKey>.AnyGroup());
                }
                catch (NotImplementedException) { }
            }
            var currentlyExecutingJobs = await Scheduler.QueryFireInstances(new FireInstanceQuery());
            IEnumerable<object> pausedJobGroups = null;
            IEnumerable<object> pausedTriggerGroups = null;
            IEnumerable<ExecutionHistoryEntry> execHistory = null;
            if (!isShutdown)
            {
                try
                {
                    pausedJobGroups = await GetGroupPauseState(await Scheduler.GetJobGroupNames(), async x => await Scheduler.IsJobGroupPaused(x));
                }
                catch (NotImplementedException) { }

                try
                {
                    pausedTriggerGroups = await GetGroupPauseState(await Scheduler.GetTriggerGroupNames(), async x => await Scheduler.IsTriggerGroupPaused(x));
                }
                catch (NotImplementedException) { }
            }

            int? failedJobs = null;
            var executedJobs = metadata.JobsExecuted;

            if (histStore != null)
            {
                execHistory = await histStore?.FilterLast(10);
                executedJobs = await histStore?.GetTotalJobsExecuted();
                failedJobs = await histStore?.GetTotalJobsFailed();
            }

            var histogram = execHistory.ToHistogram(detailed: true) ?? Histogram.CreateEmpty();

            histogram.BarWidth = 14;

            return View(new
            {
                History = histogram,
                MetaData = new
                {
                    InStandbyMode = metadata.Status == SchedulerStatus.Standby,
                    Shutdown = metadata.Status == SchedulerStatus.Shutdown,
                    Started = metadata.Status == SchedulerStatus.Running,
                    metadata.SchedulerName,
                    metadata.SchedulerInstanceId,
                    SchedulerRemote = metadata.IsProxy,
                    SchedulerType = new { AssemblyQualifiedName = metadata.SchedulerTypeName },
                    metadata.Version,
                    metadata.JobStoreClustered,
                    JobStoreSupportsPersistence = metadata.JobStorePersistent,
                    JobStoreType = new { AssemblyQualifiedName = metadata.JobStoreTypeName },
                    metadata.ThreadPoolSize,
                    ThreadPoolType = new { AssemblyQualifiedName = metadata.ThreadPoolTypeName },
                },
                RunningSince = metadata.RunningSince?.UtcDateTime.ToDefaultFormat() ?? "N / A",
                UtcLabel = DateTimeSettings.UseLocalTime ? string.Empty : "UTC",
                Environment.MachineName,
                Application = Environment.CommandLine,
                JobsCount = jobKeys?.Count ?? 0,
                TriggerCount = triggerKeys?.Count ?? 0,
                ExecutingJobs = currentlyExecutingJobs.Items.Count,
                ExecutedJobs = executedJobs,
                FailedJobs = failedJobs?.ToString(CultureInfo.InvariantCulture) ?? "N / A",
                JobGroups = pausedJobGroups,
                TriggerGroups = pausedTriggerGroups,
                HistoryEnabled = histStore != null,
                EnableEdit = EnableEdit
            });
        }

        async Task<IEnumerable<object>> GetGroupPauseState(IEnumerable<string> groups, Func<string, Task<bool>> func)
        {
            var result = new List<object>();

            foreach (var name in groups.OrderBy(x => x, StringComparer.InvariantCultureIgnoreCase))
                result.Add(new { Name = name, IsPaused = await func(name) });

            return result;
        }

        public class ActionArgs
        {
            public string Action { get; set; }
            public string Name { get; set; }
            public string Groups { get; set; } // trigger-groups | job-groups
        }

        [HttpPost, JsonErrorResponse]
        public async Task Action([FromBody] ActionArgs args)
        {
            switch (args.Action.ToLower())
            {
                case "shutdown":
                    await Scheduler.Shutdown();
                    break;
                case "standby":
                    await Scheduler.Standby();
                    break;
                case "start":
                    await Scheduler.Start();
                    break;
                case "pause":
                    if (string.IsNullOrEmpty(args.Name))
                    {
                        await Scheduler.PauseAll();
                    }
                    else
                    {
                        if (args.Groups == "trigger-groups")
                            await Scheduler.PauseTriggerGroups(GroupMatcher<TriggerKey>.GroupEquals(args.Name));
                        else if (args.Groups == "job-groups")
                            await Scheduler.PauseJobGroups(GroupMatcher<JobKey>.GroupEquals(args.Name));
                        else
                            throw new InvalidOperationException("Invalid groups: " + args.Groups);
                    }
                    break;
                case "resume":
                    if (string.IsNullOrEmpty(args.Name))
                    {
                        await Scheduler.ResumeAll();
                    }
                    else
                    {
                        if (args.Groups == "trigger-groups")
                            await Scheduler.ResumeTriggerGroups(GroupMatcher<TriggerKey>.GroupEquals(args.Name));
                        else if (args.Groups == "job-groups")
                            await Scheduler.ResumeJobGroups(GroupMatcher<JobKey>.GroupEquals(args.Name));
                        else
                            throw new InvalidOperationException("Invalid groups: " + args.Groups);
                    }
                    break;
                default:
                    throw new InvalidOperationException("Invalid action: " + args.Action);
            }
        }
    }
}
