using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;
using LibGit2Sharp;

namespace PluginsPushTool.Helper
{
    class Git
    {
        public static bool CommitChanges(string repoPath, string commitMessage)
        {
            // 打开本地仓库
            using (var repo = new Repository(repoPath))
            {
                if (repo == null) return false;
                if (HasUnpulledCommits(repo))
                {
                    Console.WriteLine("存在未拉取的更新，请先拉取再提交");
                    return false;
                }

                // 1. 获取所有变动文件
                var status = repo.RetrieveStatus();

                // 2. 识别不同状态的文件
                var changedFiles = new List<string>();

                // 添加新建文件
                foreach (var entry in status.Added)
                {
                    changedFiles.Add(entry.FilePath);
                }

                // 添加修改文件
                foreach (var entry in status.Modified)
                {
                    changedFiles.Add(entry.FilePath);
                }

                // 添加删除文件
                foreach (var entry in status.Removed)
                {
                    changedFiles.Add(entry.FilePath);
                }

                // 3. 显示变动文件
                Console.WriteLine("检测到以下变动：");
                foreach (var file in changedFiles)
                {
                    Console.WriteLine($"  - {file}");
                }

                // 4. 暂存所有变动文件
                Commands.Stage(repo, "*");

                // 5. 创建Commit
                var config = repo.Config;
                string userName = config.Get<string>("user.name")?.Value;
                string userEmail = config.Get<string>("user.email")?.Value;
                var signature = new Signature(
                    new Identity($"{userName}[PluginsPushTool]", userEmail),
                    DateTimeOffset.Now
                );

                // 保存当前HEAD状态，用于比较
                Commit previousHead = repo.Head.Tip;

                var commit = repo.Commit(
                    commitMessage,
                    signature,
                    signature
                );

                if (commit.Sha == previousHead?.Sha)
                {
                    Console.WriteLine("提交失败：没有创建新的提交");
                    return false;
                }

                Console.WriteLine($"Commit成功：{commit.Sha}");
                return true;
            }
        }

        private static bool HasUnpulledCommits(Repository repo)
        {
            try
            {
                // 获取当前分支的跟踪分支
                Branch trackingBranch = repo.Head.TrackedBranch;
                if (trackingBranch == null)
                {
                    Console.WriteLine("当前分支没有跟踪远程分支，跳过检查");
                    return false;
                }

                // 获取远程分支的最后提交
                Commit remoteHead = trackingBranch.Tip;
                if (remoteHead == null)
                {
                    Console.WriteLine("无法获取远程分支信息，跳过检查");
                    return false;
                }

                // 获取本地分支的最后提交
                Commit localHead = repo.Head.Tip;

                // 检查远程分支是否领先于本地分支
                int aheadBy = repo.Commits.QueryBy(new CommitFilter
                {
                    IncludeReachableFrom = remoteHead,
                    ExcludeReachableFrom = localHead
                }).Count();

                return aheadBy > 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"检查未拉取更新时出错：{ex.Message}");
                return false;
            }
        }
    }
}
