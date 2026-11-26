using System;
using System.IO;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;

namespace HalfGripSlapPack
{
	/// <summary>Re-reads the cfg when it changes on disk, so settings read every frame can be tuned while the game runs.</summary>
	public sealed class ConfigWatcher : MonoBehaviour
	{
		private const float PollSeconds = 0.5f;
		private ConfigFile config;
		private ManualLogSource log;
		private DateTime lastWrite;
		private float nextPoll;
		private bool warned;

		internal void Initialize(ConfigFile file, ManualLogSource logger)
		{
			config = file; log = logger;
			lastWrite = WriteTime();
		}

		private void Update()
		{
			if (config == null || Time.unscaledTime < nextPoll) return;
			nextPoll = Time.unscaledTime + PollSeconds;
			DateTime write = WriteTime();
			if (write == lastWrite || write == DateTime.MinValue) return;
			// Do not write the file back while reloading: an editor may still hold it open.
			bool saveOnSet = config.SaveOnConfigSet;
			try
			{
				config.SaveOnConfigSet = false;
				config.Reload();
				lastWrite = write; warned = false;
				ModLog.Info(log, "Settings reloaded from " + Path.GetFileName(config.ConfigFilePath) + ".");
			}
			catch (Exception e)
			{
				// Usually the editor is mid-save; try again on the next poll.
				if (!warned) log.LogWarning("Could not reload settings yet: " + e.Message);
				warned = true;
			}
			finally { config.SaveOnConfigSet = saveOnSet; }
		}

		private DateTime WriteTime()
		{
			try { return File.Exists(config.ConfigFilePath) ? File.GetLastWriteTimeUtc(config.ConfigFilePath) : DateTime.MinValue; }
			catch (Exception) { return DateTime.MinValue; }
		}
	}
}
