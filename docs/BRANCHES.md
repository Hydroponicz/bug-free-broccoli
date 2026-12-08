# Branch workflow

| Branch | What lives there |
|---|---|
| `main` (stable) | Features you've played and confirmed work. This is what you build Steam releases from. |
| `preview` | New and **untested** features and files. Everything new lands here first. |

## Testing a preview build in GitHub Desktop

1. **Fetch origin**, then use **Current branch** to switch to `preview`.
2. Open the project in Godot and play.
3. If it works, switch to `main`, open **Branch → Merge into current branch…**, pick `preview`, then **Push origin**.
4. If something's broken, stay on `preview` and report what happened (copy the errors from Godot's **Output** / **Debugger** panel).

Tip: Godot keeps a cache in the `.godot/` folder, which is git-ignored. If something looks stale after
switching branches, close Godot, delete `.godot/`, and reopen the project.
