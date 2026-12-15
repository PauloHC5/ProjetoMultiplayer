# Release checklist

Use this checklist before publishing version 1.0.0. It records work to verify, not claims of completed testing.

## Build and gameplay

- [ ] Open a clean clone with Unity 6000.3.18f1 and Git LFS; verify all assets import.
- [ ] Test the splash/menu flow and standalone Windows build.
- [ ] Test offline single-player, two-player and three-player local sessions.
- [ ] Test two-player and three-player online sessions, room creation/joining and disconnect handling.
- [ ] Test wave progression, queen boss, pickups, breeding sites, barriers, revival, victory and defeat.
- [ ] Check keyboard and gamepad navigation, controller reconnection, tutorials, audio settings and pause/leave flows.
- [ ] Confirm the exact release commit and version in Unity Player Settings.

## Distribution and rights

- [ ] Review team permission for public distribution and complete contributor credits.
- [ ] Audit third-party assets, packages, audio, fonts and visual effects for source redistribution rights; preserve notices.
- [ ] Review current files and history for private credentials, tokens and personal information; revoke/rotate any exposed secrets as appropriate.
- [ ] Package the entire standalone build (not just the executable) as a ZIP.
- [ ] Publish or confirm the itch.io page, then add its verified URL to README and repository About.
- [ ] Add authorized screenshots or a gameplay GIF to README.
- [ ] Create GitHub release `v1.0.0` targeting the verified release commit; attach the tested ZIP and release notes.

## Repository settings

- [ ] Confirm repository name and visibility with the team.
- [ ] Add description, homepage and topics.
- [ ] Configure main branch rules to prevent force pushes and deletion.
- [ ] Preserve historical prototype branches.
- [ ] Keep maintenance available for post-release bug fixes; archive only if development and maintenance end.
