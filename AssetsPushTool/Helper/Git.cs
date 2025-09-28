using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Security;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using LibGit2Sharp;
using Serilog;

namespace AssetsPushTool.Helper
{
    internal class Git
    {
        public static void GetChanges(string repoPath, ref List<string> Added, ref List<string> Modified, ref List<string> Removed)
        {
            Added.Clear();
            Modified.Clear();
            Removed.Clear();
            using (var repo = new Repository(repoPath))
            {
                var status = repo.RetrieveStatus(new StatusOptions
                {
                    IncludeUntracked = true,
                    RecurseUntrackedDirs = true
                });

                Log.Information("Git 状态检测结果：");
                foreach (StatusEntry entry in status)
                {
                    Log.Information($"文件: {entry.FilePath}, 状态: {entry.State}");
                    if (entry.State == FileStatus.NewInWorkdir || entry.State == FileStatus.NewInIndex)
                    {
                        Added.Add(entry.FilePath);
                    }
                    else if (entry.State == FileStatus.ModifiedInWorkdir || entry.State == FileStatus.ModifiedInIndex)
                    {
                        Modified.Add(entry.FilePath);
                    }
                    else if (entry.State == FileStatus.DeletedFromWorkdir || entry.State == FileStatus.DeletedFromIndex)
                    {
                        Removed.Add(entry.FilePath);
                    }
                }
            }
        }

        public static string CurrentBranchName(string repoPath)
        {
            try
            {
                using (var repo = new Repository(repoPath))
                {
                    return repo.Head.TrackedBranch.RemoteName;
                }
            }
            catch (Exception ex)
            {
                return string.Empty;
            }
        }

        public static string CurrentLocalBranchName(string repoPath)
        {
            try
            {
                using (var repo = new Repository(repoPath))
                {
                    return repo.Head.FriendlyName;
                }
            }
            catch (Exception ex)
            {
                return string.Empty;
            }
        }

        public static string CurrentRemoteBranchName(string repoPath)
        {
            try
            {
                using (var repo = new Repository(repoPath))
                {
                    return repo.Head.TrackedBranch.FriendlyName;
                }
            }
            catch (Exception ex) 
            {
                return string.Empty;
            }
        }

        public static bool CommitAndPushChanges(string repoPath, List<string> CommitFiles, string commitMessage)
        {
            using (var repo = new Repository(repoPath))
            {
                if (repo == null) return false;
                var config = repo.Config;
                string userName = config.Get<string>("user.name")?.Value;
                string userEmail = config.Get<string>("user.email")?.Value;
                var signature = new Signature(
                    new Identity($"{userName}[AssetsPushTool]", userEmail),
                    DateTimeOffset.Now
                );
                try
                {
                    Commands.Stage(repo, CommitFiles);
                    Commit previousHead = repo.Head.Tip;
                    var commit = repo.Commit(
                        commitMessage,
                        signature,
                        signature
                    );

                    if (commit.Sha == previousHead?.Sha)
                    {
                        Log.Warning("提交失败：没有创建新的提交");
                        MessageBox.Show("提交失败：没有创建新的提交", "", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return false;
                    }
                    Log.Information($"Commit成功：{commit.Sha}！");
                }
                catch (Exception ex)
                {
                    Log.Error($"Commit失败：{ex.Message}");
                    MessageBox.Show($"Commit失败：{ex.Message}", "", MessageBoxButton.OK, MessageBoxImage.Error);
                    return false;
                }

                try
                {
                    Branch currentBranch = repo.Head;
                    if (currentBranch.TrackedBranch == null)
                    {
                        Log.Warning("当前分支未设置上游分支，无法推送");
                        MessageBox.Show("当前分支未设置上游分支，无法推送", "", MessageBoxButton.OK, MessageBoxImage.Error);
                        return false;
                    }
                    string branchName = currentBranch.FriendlyName;

                    var psi = new ProcessStartInfo("git")
                    {
                        Arguments = $"push origin {branchName}",
                        WorkingDirectory = repoPath,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };

                    using (var process = Process.Start(psi))
                    {
                        string output = process.StandardOutput.ReadToEnd();
                        string error = process.StandardError.ReadToEnd();
                        process.WaitForExit();

                        if (process.ExitCode == 0)
                        {
                            Log.Information("Push成功！");
                        }
                        else
                        {
                            Log.Error($"Push失败：{error}");
                            MessageBox.Show($"Push失败：{error}", "", MessageBoxButton.OK, MessageBoxImage.Error);
                            return false;
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log.Error($"Push失败：{ex.Message}");
                    MessageBox.Show($"Push失败：{ex.Message}", "", MessageBoxButton.OK, MessageBoxImage.Error);
                    return false;
                }
                return true;
            }
        }

        public static bool HasUnpulledCommits(string repoPath)
        {
            using (var repo = new Repository(repoPath))
            {
                try
                {
                    // 获取当前分支的跟踪分支
                    Branch trackingBranch = repo.Head.TrackedBranch;
                    if (trackingBranch == null)
                    {
                        Log.Warning("当前分支没有跟踪远程分支");
                        MessageBox.Show("当前分支没有跟踪远程分支，请跟踪远程分支进行提交", "", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return true;
                    }

                    // 获取远程分支的最后提交
                    Commit remoteHead = trackingBranch.Tip;
                    if (remoteHead == null)
                    {
                        Log.Warning("无法获取远程分支信息");
                        MessageBox.Show("无法获取远程分支信息，请跟踪远程分支进行提交", "", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return true;
                    }

                    // 获取本地分支的最后提交
                    Commit localHead = repo.Head.Tip;

                    // 检查远程分支是否领先于本地分支
                    int aheadBy = repo.Commits.QueryBy(new CommitFilter
                    {
                        IncludeReachableFrom = remoteHead,
                        ExcludeReachableFrom = localHead
                    }).Count();

                    if (aheadBy > 0)
                    {
                        Log.Warning("存在未拉取的更新，请先拉取再提交");
                        MessageBox.Show("存在未拉取的更新，请先拉取再提交", "", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }

                    return aheadBy > 0;
                }
                catch (Exception ex)
                {
                    Log.Error($"检查未拉取更新时出错：{ex.Message}");
                    MessageBox.Show($"检查未拉取更新时出错：{ex.Message}", "", MessageBoxButton.OK, MessageBoxImage.Error);
                    return false;
                }
            }
        }
    }
}
