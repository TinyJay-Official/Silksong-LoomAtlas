using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace LoomOffline {
    // Local checks expose only known status values. Keep raw log lines in the game directory.
    sealed class DiagnosticReport {
        internal const string Issues="game_missing game_multiple game_mismatch loader_missing loader_invalid loader_disabled plugin_missing plugin_invalid plugin_duplicate plugin_outdated world_missing world_invalid resources_missing resources_invalid photos_incomplete f1_duplicate f1_unrecognized f1_missing old_map other_map managed_profile log_missing log_stale log_unreadable plugin_not_loaded init_incomplete plugin_error key_changed access_denied game_running unknown";
        internal const string Events="loader_started chain_started manager_loaded manager_skipped map_loading photos_indexed map_ready map_skipped file_missing dependency_error type_error access_error config_error io_error map_error chain_complete version_conflict gameplay_ready open_requested open_blocked map_opened bench_blocked";
        internal const string States="VERIFIED NEEDS_REPAIR NOT_FOUND MULTIPLE_GAMES VERSION_MISMATCH CHECK_LOADER DUPLICATE_MOD MANAGED_PROFILE OLD_MAP OTHER_MAP ACCESS UNKNOWN ERROR NEWER_VERSION GAME_RUNNING";
        internal string game="unknown",loader="unknown",plugin="unknown",setup="UNKNOWN",log="unknown",f1="unknown";
        internal readonly List<string> issues=new List<string>(),events=new List<string>();
        internal static bool Choice(string value,string choices){return choices.Split(' ').Contains(value,StringComparer.Ordinal);}
        internal static string Only(string value,string choices){
            if(!Choice(value,choices))throw new InvalidOperationException("报告包含未识别的状态，已停止。");
            return value;
        }
        internal static string VersionOf(string v){
            if(!String.IsNullOrEmpty(v) && Regex.IsMatch(v,@"\A[0-9]{1,10}(?:\.[0-9]{1,10}){1,3}\z",RegexOptions.CultureInvariant))return v;
            return Only(v,"missing unknown invalid multiple");
        }
        internal void Flag(string s){
            Only(s,Issues);
            if(issues.Count<24 && !issues.Contains(s))issues.Add(s);
        }
        internal void Step(string s){
            Only(s,Events);
            // Keep one copy of each milestone. No timestamps, occurrences or input values.
            if(events.Count<24 && !events.Contains(s))events.Add(s);
        }
        internal Dictionary<string,object> LocalStatus(){
            if(issues.Count>24 || events.Count>24 || issues.Distinct().Count()!=issues.Count || events.Distinct().Count()!=events.Count)
                throw new InvalidOperationException("请重新检测本机状态。");
            return new Dictionary<string,object>{
                {"version",VersionOf(Bundle.Version)},
                {"game",Only(game,"33502 unknown mismatch missing")},{"loader",VersionOf(loader)},{"plugin",VersionOf(plugin)},
                {"setup",Only(setup,States)},{"log",Only(log,"missing unreadable stale no_plugin loading ready error unknown")},
                {"f1",Only(f1,"missing single duplicate unrecognized mixed unknown")},
                {"issues",issues.Select(s=>Only(s,Issues)).ToArray()},{"events",events.Select(s=>Only(s,Events)).ToArray()}
            };
        }
    }
}
