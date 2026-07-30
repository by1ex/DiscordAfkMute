using System.Runtime.InteropServices;
using System.Security.Principal;
using DiscordAfkMute.Core.Services;

namespace DiscordAfkMute.Services;

/// <summary>
/// Управляет планировщиком задач Windows через позднее COM-связывание (IDispatch/dynamic).
/// Дополнительные NuGet-пакеты не требуются — COM-сервер предоставляется Windows
/// через <c>taskschd.dll</c> / ProgID <c>Schedule.Service</c>.
/// </summary>
public sealed class TaskSchedulerService : ITaskSchedulerService
{
    // Константы COM-интерфейса планировщика задач.
    private const int TASK_CREATE_OR_UPDATE = 6;
    private const int TASK_LOGON_INTERACTIVE_TOKEN = 3;
    private const int TASK_RUNLEVEL_HIGHEST = 1;
    private const int TASK_INSTANCES_IGNORE_NEW = 2;
    private const int TASK_TRIGGER_LOGON = 9;
    private const int TASK_ACTION_EXEC = 0;

    public void CreateLogonTask(
        string taskName,
        string exePath,
        string arguments,
        string workingDirectory)
    {
        dynamic scheduler = CreateSchedulerInstance();
        try
        {
            scheduler.Connect(null, null, null, null);
            dynamic rootFolder = scheduler.GetFolder("\\");
            dynamic taskDef = scheduler.NewTask(0);

            taskDef.RegistrationInfo.Description = "Discord AFK Mute — автозапуск с повышенными правами";

            // Участник: запуск с наивысшим уровнем прав только для текущего пользователя.
            string currentUser = WindowsIdentity.GetCurrent().Name;
            taskDef.Principal.RunLevel = TASK_RUNLEVEL_HIGHEST;
            taskDef.Principal.LogonType = TASK_LOGON_INTERACTIVE_TOKEN;
            taskDef.Principal.UserId = currentUser;

            // Настройки задачи.
            taskDef.Settings.MultipleInstances = TASK_INSTANCES_IGNORE_NEW;
            taskDef.Settings.DisallowStartIfOnBatteries = false;
            taskDef.Settings.StopIfGoingOnBatteries = false;
            taskDef.Settings.ExecutionTimeLimit = "PT0S"; // Без ограничения времени выполнения.

            // Триггер: вход текущего пользователя в систему.
            dynamic trigger = taskDef.Triggers.Create(TASK_TRIGGER_LOGON);
            trigger.UserId = currentUser;

            // Действие: запуск исполняемого файла.
            dynamic action = taskDef.Actions.Create(TASK_ACTION_EXEC);
            action.Path = exePath;
            action.Arguments = arguments;
            action.WorkingDirectory = workingDirectory;

            // Регистрируем задачу (TASK_CREATE_OR_UPDATE, интерактивный токен входа).
            rootFolder.RegisterTaskDefinition(
                taskName, taskDef,
                TASK_CREATE_OR_UPDATE,
                null, null,
                TASK_LOGON_INTERACTIVE_TOKEN,
                null);
        }
        finally
        {
            Marshal.ReleaseComObject(scheduler);
        }
    }

    public void DeleteTask(string taskName)
    {
        dynamic scheduler = CreateSchedulerInstance();
        try
        {
            scheduler.Connect(null, null, null, null);
            dynamic rootFolder = scheduler.GetFolder("\\");
            try { rootFolder.DeleteTask(taskName, 0); }
            catch { /* Задача не найдена — это допустимо. */ }
        }
        finally
        {
            Marshal.ReleaseComObject(scheduler);
        }
    }

    public bool TaskExists(string taskName)
    {
        dynamic scheduler = CreateSchedulerInstance();
        try
        {
            scheduler.Connect(null, null, null, null);
            dynamic rootFolder = scheduler.GetFolder("\\");
            try
            {
                _ = rootFolder.GetTask(taskName);
                return true;
            }
            catch
            {
                return false;
            }
        }
        finally
        {
            Marshal.ReleaseComObject(scheduler);
        }
    }

    // ── вспомогательные методы ────────────────────────────────────────────────

    private static dynamic CreateSchedulerInstance()
    {
        var schedulerType = Type.GetTypeFromProgID("Schedule.Service")
            ?? throw new InvalidOperationException(
                   "COM-сервер планировщика задач (Schedule.Service) недоступен.");
        return Activator.CreateInstance(schedulerType)
            ?? throw new InvalidOperationException(
                   "Не удалось создать экземпляр COM-объекта планировщика задач.");
    }
}
