using RaceLib.Format;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Timing;
using Tools;
using Xunit;

// The database factory and the working directory are process wide.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace RaceLib.Tests
{
    /// <summary>What a pilot did in a race: valid laps after the holeshot, total time and time of the holeshot.</summary>
    public record Flight(string Pilot, int Laps, double Seconds, double Holeshot = 2);

    /// <summary>
    /// A real event in a temporary folder, with a finished time trial round, to run Lua formats
    /// through the same path as the application.
    /// </summary>
    public sealed class ScriptedEvent : IDisposable
    {
        private const int Laps = 3;

        private readonly DirectoryInfo directory;
        private readonly DirectoryInfo scripts;
        private readonly Profile profile;
        private readonly Guid eventId;

        private DateTime clock = DateTime.Now.AddDays(-1);

        public EventManager EventManager { get; private set; }

        /// <summary>The pilots, named P1, P2... in qualifying order.</summary>
        public Pilot[] Pilots { get; private set; }

        public Stage Stage { get; private set; }

        public Round[] Rounds => EventManager.RoundManager.GetStageRounds(Stage).ToArray();

        public ScriptedEvent(int pilotCount, Channel[] channels)
        {
            directory = Directory.CreateTempSubdirectory("RaceLib.Tests");
            scripts = directory.CreateSubdirectory("scripts");
            foreach (FileInfo script in new DirectoryInfo(Path.Combine(AppContext.BaseDirectory, "scripts")).GetFiles("*.lua"))
                script.CopyTo(Path.Combine(scripts.FullName, script.Name));

            IOTools.WorkingDirectory = directory;
            DatabaseFactory.Init(new DB.DatabaseFactory(directory, directory.CreateSubdirectory("events")));
            Logger.Init(directory.CreateSubdirectory("log"));
            Logger.AllLog.WriteToConsole = false;
            profile = new Profile(directory, "Tests");
            TimingSystemSettings.Write(profile, new TimingSystemSettings[] { new DummySettings() });

            Event ev = new Event
            {
                Name = "Scripted event",
                EventType = EventTypes.TimeTrial,
                Laps = Laps,
                Channels = channels,
            };
            using (IDatabase db = DatabaseFactory.Open(Guid.Empty))
            {
                db.Insert(ev);
            }
            eventId = ev.ID;

            Open();
            AddPilots(pilotCount);
        }

        public ScriptedEvent(int pilotCount, int channelCount)
            : this(pilotCount, Channel.RaceBand.Take(channelCount).ToArray())
        {
        }

        public void Dispose()
        {
            directory.Delete(true);
        }

        /// <summary>Loads the event again from the database, as a restart of the application does.</summary>
        public void Reopen()
        {
            Open();
            Pilots = Pilots.Select(p => EventManager.Event.Pilots.First(q => q.ID == p.ID)).ToArray();
            Stage = EventManager.RoundManager.Rounds.Select(r => r.Stage).First(s => s != null && s.ID == Stage.ID);
        }

        public void AddScript(string filename, string source)
        {
            File.WriteAllText(Path.Combine(scripts.FullName, filename), source);
        }

        /// <summary>Changes the text of a script, such as a constant.</summary>
        public void EditScript(string filename, string oldText, string newText)
        {
            string path = Path.Combine(scripts.FullName, filename);
            string source = File.ReadAllText(path);
            if (!source.Contains(oldText))
                throw new ArgumentException($"'{oldText}' is not in {filename}");
            File.WriteAllText(path, source.Replace(oldText, newText));
        }

        /// <summary>Adds the format to the event, seeded in qualifying order unless other pilots are given.</summary>
        public void StartStage(string scriptFilename, Pilot[] pilots = null)
        {
            EventManager.RoundManager.GenerateStageRound(EventManager.RoundManager.Rounds.Last(), StageTypes.Default, pilots ?? Pilots, stage =>
            {
                stage.Name = scriptFilename;
                stage.ScriptFormatFilename = scriptFilename;
                Stage = stage;
            });
        }

        /// <summary>The races of a round of the stage, as pilot names. The index starts at 1.</summary>
        public string[][] Races(int stageIndex)
        {
            return GetRaces(stageIndex).Select(r => r.Pilots.Select(p => p.Name).OrderBy(Number).ToArray()).ToArray();
        }

        public Race[] GetRaces(int stageIndex)
        {
            return EventManager.RaceManager.GetRaces(Rounds[stageIndex - 1]).OrderBy(r => r.RaceNumber).ToArray();
        }

        /// <summary>Flies every race of a round, the pilots finishing in the order given. The others do not start.</summary>
        public void FlyRound(int stageIndex, params string[] finishingOrder)
        {
            foreach (Race race in GetRaces(stageIndex))
                FlyRace(race, finishingOrder);
        }

        /// <summary>Flies a race, the pilots finishing in the order given. The others do not start.</summary>
        public void FlyRace(Race race, params string[] finishingOrder)
        {
            FlyRace(race, finishingOrder.Select((name, rank) => new Flight(name, Laps, 60 + rank * 3)).ToArray());
        }

        public void FlyRace(Race race, params Flight[] flights)
        {
            race.Start = clock;
            race.TargetLaps = Laps;

            foreach (Pilot pilot in race.Pilots)
            {
                Flight flight = flights.FirstOrDefault(f => f.Pilot == pilot.Name);
                if (flight != null)
                    EventManager.RaceManager.AddLapsToRace(race, pilot, GetDetections(flight));
            }

            clock = clock.AddMinutes(5);
            race.End = clock;
            using (IDatabase db = DatabaseFactory.Open(EventManager.EventId))
            {
                db.Update(race);
            }
            EventManager.ResultManager.SaveResults(race);
        }

        /// <summary>Corrects the finish position of a pilot after their race.</summary>
        public void CorrectResult(int stageIndex, string pilot, int position)
        {
            Race race = GetRaces(stageIndex).First(r => r.Pilots.Any(p => p.Name == pilot));
            EventManager.ResultManager.SetResult(race, race.Pilots.First(p => p.Name == pilot), position, 0, false);
        }

        public StandingsResult GetStandings()
        {
            Pilot[] pilots = EventManager.RaceManager.Races.Where(r => r.Round?.Stage == Stage).SelectMany(r => r.Pilots).Distinct().ToArray();
            return ((LuaRoundFormat)EventManager.RoundManager.GetRoundFormat(Stage)).GetStandings(pilots);
        }

        // The holeshot, then evenly spaced laps up to the total time.
        private IEnumerable<DateTime> GetDetections(Flight flight)
        {
            if (flight.Laps == 0)
                return new[] { clock.AddSeconds(flight.Seconds) };

            double lap = (flight.Seconds - flight.Holeshot) / flight.Laps;
            return Enumerable.Range(0, flight.Laps + 1).Select(i => clock.AddSeconds(flight.Holeshot + i * lap));
        }

        private static int Number(string pilotName)
        {
            return int.Parse(pilotName.Substring(1));
        }

        private void Open()
        {
            EventManager = new EventManager(profile);
            using (WorkQueue queue = new WorkQueue("Load"))
            using (ManualResetEvent done = new ManualResetEvent(false))
            {
                WorkSet set = new WorkSet();
                Exception error = null;
                set.OnError += (item, e) => { error = e; done.Set(); };
                EventManager.LoadEvent(set, queue, eventId);
                EventManager.LoadRaces(set, queue);
                queue.Enqueue(set, "Done", () => done.Set());
                done.WaitOne();
                Assert.Null(error);
            }
        }

        private void AddPilots(int count)
        {
            Channel[] channels = EventManager.Channels;
            List<Pilot> pilots = new List<Pilot>();
            for (int i = 0; i < count; i++)
            {
                Pilot pilot = EventManager.GetCreatePilot("P" + (i + 1));
                EventManager.AddPilot(pilot, channels[i % channels.Length]);
                pilots.Add(pilot);
            }
            Pilots = pilots.ToArray();

            Round qualifying = EventManager.RoundManager.CreateEmptyRound(EventTypes.TimeTrial);
            for (int i = 0; i < count; i += channels.Length)
            {
                Race race = EventManager.RaceManager.AddRaceToRound(qualifying);
                EventManager.RaceManager.SetRacePilots(race, pilots.Skip(i).Take(channels.Length).Select((p, c) => Tuple.Create(p, channels[c])), false);
                FlyRace(race, race.Pilots.Select(p => p.Name).ToArray());
            }
        }
    }
}
