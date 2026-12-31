using System.Linq;
using NUnit.Framework;

namespace Kaoline.Tests
{
    public sealed class StageRunTests
    {
        [Test]
        public void SampleNightReactionsUseMaskedTextOnBothLayouts()
        {
            foreach (var stage in StageCatalog.Load().Stages.Where(s => s.day >= 3))
            foreach (var letter in stage.letters)
            foreach (var reaction in new[] { letter.superReaction, letter.goodReaction, letter.wrongReaction })
            {
                Assert.That(reaction.text, Does.StartWith("(###)").And.Not.Match("[가-힣]"), letter.id);
                Assert.That(reaction.desktopText, Is.EqualTo(reaction.text), letter.id);
            }
        }

        [Test]
        public void DiscoveryReportsOnlyNewLockedFacesAndNeverReplaysRestoredOnes()
        {
            var stage = StageDefinition.Load();
            var post = stage.FindPost("R3");
            post.reveals = new[] { "HAPPY", "Emoji09_Berry", "BUN", "BUN", "unknown", "JOY" };
            var run = new StageRun(stage);
            int events = 0;
            run.Discovered += (message, faces) =>
            {
                events++;
                Assert.That(message, Is.SameAs(post));
                CollectionAssert.AreEqual(new[] { "BUN", "JOY" }, faces.Select(f => f.id));
            };
            Assert.That(run.Witness(post).Count, Is.EqualTo(2));
            Assert.That(run.Witness(post), Is.Empty);
            CollectionAssert.AreEqual(new[] { ("BUN", false), ("JOY", false) },
                run.DiscoveryNotices.Select(n => (n.face.id, n.tutorial)));
            var restored = new StageRun(stage);
            restored.Discovered += (_, _) => events++;
            Assert.That(restored.RestoreWitnesses(run.Witnessed.ToArray(), false), Is.True);
            Assert.That(restored.Witness(post), Is.Empty);
            Assert.That(restored.DiscoveryNotices, Is.Empty);
            var next = new StageRun(stage, run);
            Assert.That(next.Witness(post), Is.Empty);
            Assert.That(events, Is.EqualTo(1));
        }

        [Test]
        public void SkippingDaysListsMissedRevealsWithoutGrantingThem()
        {
            var catalog = StageCatalog.Load();
            var preview = new ScenePreviewConfig { day = 2, screen = ScenePreviewConfig.StartScreen.Day };
            var skipped = preview.Start(catalog).Run;
            var continued = new StageRun(catalog.OnDay(2), new StageRun(catalog.Default));
            foreach (var run in new[] { skipped, continued })
            {
                foreach (var id in new[] { "BUN", "JOY" })
                {
                    var face = run.Stage.FindFace(id);
                    Assert.That(run.Listed(face), Is.True, id);
                    Assert.That(run.Available(face), Is.False, id);
                }
                Assert.That(run.Witnessed, Is.Empty);
                Assert.That(run.DiscoveryNotices, Is.Empty);
            }
        }

        [TestCase(1, 49, 115, "Standard")]
        [TestCase(1, 50, 115, "Special")]
        [TestCase(1, 99, 115, "Special")]
        [TestCase(1, 100, 115, "Bad")]
        [TestCase(20, 100, 115, "Bad")]
        [TestCase(20, 99, 115, "Good")]
        [TestCase(20, 50, 116, "Normal")]
        [TestCase(20, 0, 0, "Unrated")]
        public void NightResolvesOnlyAfterTheLastReply(int day, int suspicion, int goal, string expected)
        {
            var catalog = StageCatalog.Load();
            catalog.followerGoal = goal;
            var stage = CampaignFixture.Create();
            stage.day = day;
            stage.rewards.upload.suspicion = suspicion;
            stage.rewards.superReply.suspicion = 0;
            var run = new StageRun(stage);
            foreach (var id in stage.trend.clueIds) run.AddScrap(id);
            run.PublishSymbols(new string[0]);
            run.OpenEvening();
            foreach (var letter in stage.letters)
            {
                Assert.That(run.ResolveNight(catalog), Is.EqualTo(NightOutcome.InProgress));
                run.Reply(letter.id, letter.best[0]);
            }
            Assert.That(run.Suspicion, Is.EqualTo(suspicion));
            Assert.That(run.Followers, Is.EqualTo(115));
            Assert.That(run.ResolveNight(catalog).ToString(), Is.EqualTo(expected));
        }

        [TestCase(105, 100, 95)]
        [TestCase(2, 2, 0)]
        [TestCase(-5, 0, 0)]
        public void SuspicionIsBoundedAfterEveryDecision(int initial, int published, int afterReply)
        {
            var stage = CampaignFixture.Create();
            stage.rewards.upload.suspicion = initial;
            var run = new StageRun(stage);
            foreach (var clue in stage.trend.clueIds) run.AddScrap(clue);
            run.PublishSymbols(new string[0]);
            Assert.That(run.Suspicion, Is.EqualTo(published));
            run.OpenEvening();
            var letter = stage.letters[0];
            run.Reply(letter.id, letter.best[0]);
            Assert.That(run.Suspicion, Is.EqualTo(afterReply));
            Assert.That(run.ReplyChange(letter.id).OldSuspicion, Is.EqualTo(published));
            Assert.That(run.ReplyChange(letter.id).Suspicion, Is.EqualTo(afterReply));
        }

        [TestCase("source1", 1, "source1", ScrapState.Matched)]
        [TestCase("source1", 2, "source4", ScrapState.Matched)]
        [TestCase("source3", 1, "source3", ScrapState.Miss)]
        [TestCase("source3", 2, "source4", ScrapState.Miss)]
        public void RemovingEitherSlotPreservesOnlyTheOther(string second, int slot, string kept, ScrapState state)
        {
            var run = new StageRun(CampaignFixture.Create());
            Assert.That(run.Scraps.State, Is.EqualTo(ScrapState.Empty));
            Assert.That(run.AddScrap("source4"), Is.EqualTo(Connection.Partial));
            Assert.That(run.AddScrap("source4"), Is.EqualTo(Connection.Invalid));
            run.AddScrap(second);
            Assert.That(run.Scraps.State, Is.EqualTo(state));
            Assert.That(run.AddScrap("source6"), Is.EqualTo(Connection.Invalid));
            Assert.That(run.RemoveScrap(slot), Is.True);
            Assert.That(run.Scraps.Items[0].id, Is.EqualTo(kept));
            Assert.That(run.Scraps.State, Is.EqualTo(ScrapState.Partial));
            Assert.That(run.HasDraft, Is.False);
            Assert.That(run.RemoveScrap(2), Is.False);
            Assert.That(run.RemoveScrap(1), Is.True);
            Assert.That(run.Scraps.State, Is.EqualTo(ScrapState.Empty));
        }

        [Test]
        public void PublishedScrapsCannotChange()
        {
            var run = new StageRun(CampaignFixture.Create());
            run.AddScrap("source1");
            Assert.That(run.AddScrap("source4"), Is.EqualTo(Connection.Found));
            Assert.That(run.PublishSymbols(new string[0]), Is.True);
            Assert.That(run.RemoveScrap(1), Is.False);
            Assert.That(run.AddScrap("source3"), Is.EqualTo(Connection.Invalid));
        }

        [Test]
        public void EmojiNeverChangesUploadScoreEvenIfConfiguredAsBonus()
        {
            var stage = CampaignFixture.Create();
            const string berry = "Emoji09_Berry";
            stage.trend.accepted = new[] { berry, "HAPPY" };
            ScoreChange Publish(params string[] ids)
            {
                var run = new StageRun(stage);
                run.Connect("source4", "source1");
                Assert.That(run.PublishSymbols(ids), Is.True);
                return run.UploadChange;
            }
            Assert.That(Publish(berry, berry), Is.EqualTo(Publish()));
            var happy = Publish("HAPPY");
            Assert.That(happy.Bonus, Is.Positive);
            Assert.That(Publish(berry, "HAPPY"), Is.EqualTo(happy));
        }

        [Test]
        public void UploadedPostOwnsConversationAndRetainsItsContent()
        {
            var run = new StageRun(CampaignFixture.Create());
            Assert.That(run.Reply("fan1", "HAPPY"), Is.EqualTo(Judgment.None));
            run.Connect("source4", "source1");
            var symbols = new[] { "HAPPY", "Emoji09_Berry", "HAPPY" };
            Assert.That(run.PublishSymbols(symbols), Is.True);
            symbols[0] = "TEAR";
            var post = run.Upload;
            Assert.That(post.Body, Is.EqualTo(run.Stage.trend.title));
            Assert.That(post.Symbols.Select(x => x.id), Is.EqualTo(new[] { "HAPPY", "Emoji09_Berry", "HAPPY" }));
            Assert.That(post.Sources.Select(x => x.id), Is.EqualTo(new[] { "source4", "source1" }));
            Assert.That(post.Media, Is.EqualTo("Prototype0"));
            Assert.That(run.Followers, Is.EqualTo(60));
            Assert.That(run.OpenEvening(), Is.True);
            Assert.That(run.OpenEvening(), Is.False);
            Assert.That(post.Comments[0].link, Is.EqualTo("source2"));
            foreach (var comment in post.Comments.Reverse())
            {
                Assert.That(run.Reply(comment.id, comment.best.Last()), Is.EqualTo(Judgment.Super));
                Assert.That(run.Reply(comment.id, "TEAR"), Is.EqualTo(Judgment.None));
                Assert.That(run.Upload, Is.SameAs(post));
            }
            Assert.That(run.Answered, Is.EqualTo(5));
            Assert.That(run.Followers, Is.EqualTo(135));
        }

        [Test]
        public void EachCommentScoresAllFacesOnce()
        {
            var stage = CampaignFixture.Create();
            foreach (var comment in stage.letters)
            foreach (var face in stage.faces)
            {
                var run = new StageRun(stage);
                run.Connect("source1", "source4");
                run.PublishSymbols(new string[0]);
                run.OpenEvening();
                var expected = face.emoji ? Judgment.None : comment.best.Contains(face.id) ? Judgment.Super :
                    comment.good.Contains(face.id) ? Judgment.Good : Judgment.Wrong;
                Assert.That(run.Reply(comment.id, face.id), Is.EqualTo(expected));
                Assert.That(run.Result(comment.id).grade, Is.EqualTo(expected));
                Assert.That(run.Reply(comment.id, face.id), Is.EqualTo(Judgment.None));
                Assert.That(run.Answered, Is.EqualTo(face.emoji ? 0 : 1));
            }
        }

        [Test]
        public void AlternativeCombinationsAndEquivalentClueGroupsMatch()
        {
            var stage = CampaignFixture.Create();
            // 2-slot [Image, Text] puzzle with OR combination + equivalent group (like Stage 6)
            stage.posts[0].clues = new[] { new Clue { id = "parfait", kind = ScrapKind.Image, media = stage.posts[0].media, polygon = stage.posts[0].polygon } };
            stage.posts[1].clues = new[]
            {
                new Clue { id = "villain_img", kind = ScrapKind.Image, media = stage.posts[1].media, polygon = stage.posts[1].polygon },
                new Clue { id = "villain_txt", kind = ScrapKind.Text, words = stage.posts[1].words, polygon = stage.posts[1].polygon }
            };
            stage.posts[2].clues = new[]
            {
                new Clue { id = "ice_1", kind = ScrapKind.Text, words = stage.posts[2].words, polygon = stage.posts[2].polygon },
                new Clue { id = "ice_2", kind = ScrapKind.Text, words = stage.posts[2].words, polygon = stage.posts[2].polygon }
            };
            stage.trend.slots = new[] { ScrapKind.Image, ScrapKind.Text };
            stage.trend.clueIds = new[] { "parfait", "villain_txt" };
            stage.trend.alternatives = new[]
            {
                new ClueCombination
                {
                    required = new[]
                    {
                        new ClueGroup { pieceIds = new[] { "villain_img" } },
                        new ClueGroup { pieceIds = new[] { "ice_1", "ice_2" } }
                    }
                }
            };

            // Primary combo matches
            var runA = new StageRun(stage, enforceSlotTypeHint: true);
            Assert.That(runA.AddScrap("parfait"), Is.EqualTo(Connection.Partial));
            Assert.That(runA.AddScrap("villain_txt"), Is.EqualTo(Connection.Found));
            Assert.That(runA.HasDraft, Is.True);

            // Alternative combo with equivalent piece matches
            var runB = new StageRun(stage, enforceSlotTypeHint: true);
            Assert.That(runB.AddScrap("ice_2"), Is.EqualTo(Connection.Partial));
            Assert.That(runB.AddScrap("villain_img"), Is.EqualTo(Connection.Found));
            Assert.That(runB.HasDraft, Is.True);

            // Mixed across combos misses
            var runMiss = new StageRun(stage, enforceSlotTypeHint: true);
            Assert.That(runMiss.AddScrap("parfait"), Is.EqualTo(Connection.Partial));
            Assert.That(runMiss.AddScrap("ice_1"), Is.EqualTo(Connection.Miss));
            Assert.That(runMiss.Scraps.MatchCount, Is.EqualTo(1));

            // Two equivalent pieces from the same group only count as 1 match when hint is OFF
            var runDup = new StageRun(stage, enforceSlotTypeHint: false);
            Assert.That(runDup.AddScrap("ice_1"), Is.EqualTo(Connection.Partial));
            Assert.That(runDup.AddScrap("ice_2"), Is.EqualTo(Connection.Miss));
            Assert.That(runDup.Scraps.MatchCount, Is.EqualTo(1));
        }

        [Test]
        public void SlotTypeHintOptionTogglesTypeEnforcementAndNeutralSlots()
        {
            var stage = CampaignFixture.Create();
            stage.posts[0].clues = new[] { new Clue { id = "img_a", kind = ScrapKind.Image, media = stage.posts[0].media, polygon = stage.posts[0].polygon } };
            stage.posts[1].clues = new[]
            {
                new Clue { id = "img_b", kind = ScrapKind.Image, media = stage.posts[1].media, polygon = stage.posts[1].polygon },
                new Clue { id = "txt_b", kind = ScrapKind.Text, words = stage.posts[1].words, polygon = stage.posts[1].polygon }
            };
            stage.trend.slots = new[] { ScrapKind.Image, ScrapKind.Text };
            stage.trend.clueIds = new[] { "img_a", "txt_b" };

            var enforced = new StageRun(stage, enforceSlotTypeHint: true);
            Assert.That(enforced.EnforceSlotTypeHint, Is.True);
            Assert.That(enforced.Scraps.KindAt(0), Is.EqualTo(ScrapKind.Image));
            Assert.That(enforced.Scraps.KindAt(1), Is.EqualTo(ScrapKind.Text));
            Assert.That(enforced.AddScrap("img_a"), Is.EqualTo(Connection.Partial));
            Assert.That(enforced.Scraps.CanAdd(stage.FindPiece("img_b")), Is.False);
            Assert.That(enforced.AddScrap("img_b"), Is.EqualTo(Connection.Invalid));

            var relaxed = new StageRun(stage, enforceSlotTypeHint: false);
            Assert.That(relaxed.EnforceSlotTypeHint, Is.False);
            Assert.That(relaxed.Scraps.KindAt(0), Is.EqualTo(ScrapKind.Any));
            Assert.That(relaxed.Scraps.KindAt(1), Is.EqualTo(ScrapKind.Any));
            Assert.That(relaxed.AddScrap("img_a"), Is.EqualTo(Connection.Partial));
            Assert.That(relaxed.Scraps.CanAdd(stage.FindPiece("img_b")), Is.True);
            Assert.That(relaxed.AddScrap("img_b"), Is.EqualTo(Connection.Miss));

            // Re-enabling slot hint evicts incompatible second image
            relaxed.SetEnforceSlotTypeHint(true);
            Assert.That(relaxed.Scraps.Items.Count, Is.EqualTo(1));
            Assert.That(relaxed.Scraps.State, Is.EqualTo(ScrapState.Partial));
        }

        [Test]
        public void SharedFaceMasterHas22KaomojiWithUnifiedJoyAndLongestMatchScan()
        {
            var stage = StageCatalog.Load().Default;
            var kaomoji = stage.faces.Where(f => !f.emoji).ToArray();
            Assert.That(kaomoji.Length, Is.EqualTo(22));
            Assert.That(kaomoji.OrderBy(f => f.sortOrder).Select(f => f.id), Is.EqualTo(
                "HAPPY JOY ADORING CHEER THUMBS SMIRK YUM DASH SWEAT TEAR RAGE SIGH GASP SHOCK SOB FURY BUN PAT WRITE SPARK MAGIC VILLAIN".Split(' ')));
            Assert.That(stage.faces.Where(f => f.emoji && f.sortOrder > 0).OrderBy(f => f.sortOrder).Select(f => f.body),
                Is.EqualTo("🐰 🪄 🩷 💜 💔 🍰 🍧 💫 🎀 ☂️".Split(' ')));
            Assert.That(stage.FindFace("SMIRK").locked, Is.True);
            Assert.That(stage.FindFace("JOY").body, Is.EqualTo("(°▽°)💡!"));

            var added = new[] { "MAGIC", "DASH", "CHEER", "WRITE", "PAT", "THUMBS", "SIGH", "FURY", "VILLAIN" };
            foreach (var id in added)
            {
                var face = stage.FindFace(id);
                Assert.That(face, Is.Not.Null, id);
                Assert.That(face.locked, Is.True, id);
                Assert.That(face.emoji, Is.False, id);
            }

            var scanner = new TextTokenScanner(stage.faces);
            var magic = stage.FindFace("MAGIC").body;
            var tokens = scanner.Scan("테스트 " + magic + " 끝").ToArray();
            Assert.That(tokens.Count(t => t.Kind == TextTokenKind.Kaomoji && t.FaceId == "MAGIC"), Is.EqualTo(1));
            Assert.That(tokens.Any(t => t.Kind == TextTokenKind.Emoji), Is.False);
        }

        [TestCase(7, "s07_modern", "s07_queue", "s07_bar", "SPARK")]
        [TestCase(7, "s07_bar", "s07_retro", "s07_modern", "SPARK")]
        [TestCase(8, "s08_cosplay", "s08_taiko", "s08_pump", "MAGIC")]
        [TestCase(8, "s08_pump", "s08_console", "s08_cosplay", "MAGIC")]
        public void FinalDaysRejectSimilarPhotosAndAcceptEitherOrder(int day, string first,
            string decoy, string second, string bonus)
        {
            var stage = StageCatalog.Load().OnDay(day);
            Assert.That(stage.trend.accepted, Is.EqualTo(new[] { bonus }));
            foreach (var candidate in new[] { decoy, second })
            {
                var run = new StageRun(stage, enforceSlotTypeHint: true);
                foreach (var post in stage.posts) run.Witness(post);
                Assert.That(run.AddScrap(first), Is.EqualTo(Connection.Partial));
                Assert.That(run.AddScrap(candidate), Is.EqualTo(candidate == decoy ? Connection.Miss : Connection.Found));
            }
        }

        [Test]
        public void EightDayCampaignUnlocksAll22KaomojiAndSupportsAllStageMechanics()
        {
            var catalog = StageCatalog.Load();
            int[] expectedTotals = { 6, 12, 15, 19, 20, 21, 22, 22 };
            StageRun previous = null;

            for (int day = 1; day <= expectedTotals.Length; day++)
            {
                var stage = catalog.OnDay(day);
                Assert.That(stage, Is.Not.Null, $"Day {day} missing");
                var run = new StageRun(stage, previous, enforceSlotTypeHint: true);

                // Witness all day posts
                foreach (var post in stage.posts) run.Witness(post);

                // Day 3 & Day 6: also verify alternative OR combinations on a separate probe run
                if (day == 3)
                {
                    var altRun = new StageRun(stage, previous, enforceSlotTypeHint: true);
                    var magicClue = stage.posts.SelectMany(p => p.clues ?? System.Array.Empty<Clue>())
                        .First(c => c.tokenText == stage.FindFace("MAGIC").body);
                    Assert.That(altRun.AddScrap(magicClue.id), Is.EqualTo(Connection.Found));
                }
                else if (day == 6)
                {
                    var altRun = new StageRun(stage, previous, enforceSlotTypeHint: true);
                    var iceClue = stage.posts.SelectMany(p => p.clues ?? System.Array.Empty<Clue>())
                        .First(c => c.tokenText == "🍨");
                    Assert.That(altRun.AddScrap("s06_villain"), Is.EqualTo(Connection.Partial));
                    Assert.That(altRun.AddScrap(iceClue.id), Is.EqualTo(Connection.Found));
                }

                // Solve primary trend
                foreach (var id in stage.trend.clueIds)
                    Assert.That(run.AddScrap(id), Is.Not.EqualTo(Connection.Invalid), $"Day {day} scrap {id}");
                Assert.That(run.HasDraft, Is.True, $"Day {day} draft");

                // Publish with bonus face
                var bonusFace = stage.trend.accepted.First();
                Assert.That(run.PublishSymbols(new[] { bonusFace }), Is.True, $"Day {day} publish {bonusFace}");
                Assert.That(run.UploadChange.Bonus, Is.GreaterThan(0), $"Day {day} bonus");
                Assert.That(run.OpenEvening(), Is.True, $"Day {day} evening");

                // Witness all night letters and reply with first super answer
                foreach (var letter in stage.letters)
                {
                    run.Witness(letter);
                    Assert.That(run.Reply(letter.id, letter.best[0]), Is.EqualTo(Judgment.Super),
                        $"Day {day} reply {letter.id}");
                }
                Assert.That(run.Complete, Is.True, $"Day {day} complete");

                int unlocked = stage.faces.Count(f => !f.emoji && run.Available(f));
                Assert.That(unlocked, Is.EqualTo(expectedTotals[day - 1]), $"Day {day} cumulative kaomoji");

                var encoded = SaveService.Encode(new GameSession(run, new ReaderNavigation(stage.letters[0])));
                Assert.That(SaveService.TryDecode(encoded, stage, out var restored, previous), Is.True, $"Day {day}");
                Assert.That(restored.Run.Complete, Is.True);
                Assert.That(restored.Run.Followers, Is.EqualTo(run.Followers));
                Assert.That(restored.Run.RecentFaces, Is.EqualTo(run.RecentFaces));
                previous = restored.Run;
            }
        }
    }
}
