using Microsoft.AspNetCore.Mvc;
using Quartz;
using Themia.Quartz.Dashboard.Helpers;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Themia.Quartz.Dashboard.Controllers
{
    public class ExecutionsController : PageControllerBase
    {
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var currentlyExecutingJobs = await Scheduler.QueryFireInstances(new FireInstanceQuery());
            var now = Scheduler.TimeProvider.GetUtcNow();

            var list = new List<object>();

            foreach (var exec in currentlyExecutingJobs.Items)
            {
                list.Add(new
                {
                    Id = exec.FireInstanceId,
                    JobGroup = exec.JobKey.Group,
                    JobName = exec.JobKey.Name,
                    TriggerGroup = exec.TriggerKey.Group,
                    TriggerName = exec.TriggerKey.Name,
                    ScheduledFireTime = exec.ScheduledFireTimeUtc?.UtcDateTime.ToDefaultFormat(),
                    ActualFireTime = exec.FireTimeUtc.UtcDateTime.ToDefaultFormat(),
                    RunTime = (now - exec.FireTimeUtc).ToString("hh\\:mm\\:ss"),
                    EnableEdit = EnableEdit
                });
            }

            return View(list);
        }

        public class InterruptArgs
        {
            public string Id { get; set; }
        }

        [HttpPost, JsonErrorResponse]
        public async Task<IActionResult> Interrupt([FromBody] InterruptArgs args)
        {
            if (!await Scheduler.InterruptFireInstance(args.Id))
                throw new InvalidOperationException("Cannot interrupt execution " + args.Id);

            return NoContent();
        }
    }
}
