# Cat Panda Sort

Unity workspace for the game's environment and art production.

## Open the project

1. Install **Unity 6000.3.13f1** through Unity Hub.
2. Clone this repository, then in Unity Hub choose **Add > Add project from disk** and select the repository root.
3. Let Unity finish importing assets and packages.
4. Open `Assets/_Project/Scenes/Environment.unity`.

The starter uses the **Built-in Render Pipeline** and a 3D scene. Agree with the team before switching render pipelines or upgrading Unity, because these changes affect materials and project settings.

## Designer workflow

- Build the environment under the scene's `Environment` object. The ground is a replaceable blockout.
- Use `Gameplay` for future gameplay objects and `Lighting` for lights.
- Keep reusable environment objects in `Assets/_Project/Prefabs/Environment`.
- Put source models, textures, and materials in the matching `Assets/_Project/Art` folders. Use 1 Unity unit = 1 metre for consistent scale.
- Keep experiments in `Assets/_Project/Scenes/Sandbox`; duplicate the starter scene before trying a separate layout.
- Move or rename assets inside Unity so their `.meta` files and references stay together.
- Save the scene before committing. Avoid editing the same scene on two branches at once; reusable prefabs make collaboration easier.

## Commit and push

Commit `Assets/` **including all `.meta` files**, `Packages/`, `ProjectSettings/`, and the root documentation/configuration. Unity caches, logs, local IDE files, and builds are ignored.

```sh
git status
git add Assets Packages ProjectSettings README.md .gitignore .gitattributes
git commit -m "Set up Unity project for environment design"
git push
```

The starter provides an environment workspace, camera, lighting, and ground; gameplay is not implemented yet.
