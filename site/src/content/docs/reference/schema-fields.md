---
title: Schema field index
description: Generated field types and defaults from the published JSON schema.
---

This index is generated from the [published JSON schema](/PolyInstall/schema/v1.json). It records structural types, declared defaults and schema requirements. Semantic validation also enforces required values and combinations; use the [manifest overview](/PolyInstall/reference/manifest/) and relevant guide for those rules. An em dash means the schema does not declare a default or description.

| Field | Type | Schema requirement | Declared default | Description |
| --- | --- | --- | --- | --- |
| `metadata` | object | Optional in schema | — | — |
| `metadata.name` | string | Optional in schema | — | — |
| `metadata.version` | string | Optional in schema | — | — |
| `metadata.id` | null or string | Optional in schema | — | — |
| `metadata.publisher` | null or string | Optional in schema | — | — |
| `build` | object | Optional in schema | — | — |
| `build.output_dir` | string | Optional in schema | — | — |
| `build.output_name` | null or string | Optional in schema | — | — |
| `build.compression` | string | Optional in schema | — | — |
| `build.targets` | array of string | Optional in schema | — | — |
| `build.installer_target` | null or string | Optional in schema | — | — |
| `build.stub_path` | null or string | Optional in schema | — | — |
| `build.portable_zip` | null or object | Optional in schema | — | — |
| `build.portable_zip.source_dir` | string | Optional in schema | — | — |
| `build.portable_zip.mode` | string | Optional in schema | — | — |
| `build.signing` | null or object | Optional in schema | — | — |
| `build.signing.windows` | null or object | Optional in schema | — | — |
| `build.signing.windows.tool_path` | null or string | Optional in schema | — | — |
| `build.signing.windows.certificate_path` | null or string | Optional in schema | — | — |
| `build.signing.windows.certificate_thumbprint` | null or string | Optional in schema | — | — |
| `build.signing.windows.certificate_subject` | null or string | Optional in schema | — | — |
| `build.signing.windows.store_name` | null or string | Optional in schema | — | — |
| `build.signing.windows.store_location` | null or string | Optional in schema | — | — |
| `build.signing.windows.certificate_password_env` | null or string | Optional in schema | — | — |
| `build.signing.windows.certificate_password` | null or string | Optional in schema | — | — |
| `build.signing.windows.timestamp_url` | null or string | Optional in schema | — | — |
| `build.signing.windows.file_digest_algorithm` | string | Optional in schema | — | — |
| `build.signing.windows.timestamp_digest_algorithm` | string | Optional in schema | — | — |
| `build.signing.linux` | null or object | Optional in schema | — | — |
| `build.signing.macos` | null or object | Optional in schema | — | — |
| `build.signing.macos.codesign_path` | null or string | Optional in schema | — | — |
| `build.signing.macos.xcrun_path` | null or string | Optional in schema | — | — |
| `build.signing.macos.identity` | null or string | Optional in schema | — | — |
| `build.signing.macos.keychain` | null or string | Optional in schema | — | — |
| `build.signing.macos.timestamp` | boolean | Optional in schema | — | — |
| `build.signing.macos.options` | null or string | Optional in schema | — | — |
| `build.signing.macos.notarization_profile` | null or string | Optional in schema | — | — |
| `build.signing.macos.staple` | boolean | Optional in schema | — | — |
| `build.windows` | null or object | Optional in schema | — | — |
| `build.windows.install_scope` | string | Optional in schema | — | — |
| `build.windows.register_arp` | boolean | Optional in schema | — | — |
| `build.linux` | null or object | Optional in schema | — | — |
| `build.linux.package` | string | Optional in schema | — | — |
| `build.macos` | null or object | Optional in schema | — | — |
| `build.macos.app_bundle` | null or string | Optional in schema | — | — |
| `build.macos.package` | string | Optional in schema | — | — |
| `ui` | object | Optional in schema | — | — |
| `ui.mode` | string | Optional in schema | "wizard" | Installer presentation mode. 'wizard' (default) selects the Avalonia UI stub; 'silent' selects the UI-less stub. |
| `ui.theme` | string | Optional in schema | — | — |
| `ui.logo_path` | null or string | Optional in schema | — | — |
| `ui.assets` | array of object or null | Optional in schema | — | — |
| `ui.assets[].id` | string | Optional in schema | — | — |
| `ui.assets[].path` | string | Optional in schema | — | — |
| `ui.wizard_steps` | array of object | Optional in schema | — | — |
| `ui.wizard_steps[].type` | string | Optional in schema | — | — |
| `ui.wizard_steps[].title` | null or string | Optional in schema | — | — |
| `ui.wizard_steps[].source` | null or string | Optional in schema | — | — |
| `ui.wizard_steps[].default_path` | null or string | Optional in schema | — | — |
| `ui.wizard_steps[].show_logs` | boolean | Optional in schema | true | Whether the progress step displays its detailed install log. |
| `files` | array of object | Optional in schema | — | — |
| `files[].source_dir` | string | Optional in schema | — | — |
| `files[].include` | array of string | Optional in schema | — | — |
| `files[].exclude` | array of string or null | Optional in schema | — | — |
| `files[].features` | array of string or null | Optional in schema | — | Optional list of feature ids this entry belongs to. When null or empty, the matched files are always installed (core). When set, the matched files are only installed if at least one referenced feature is selected. |
| `file_associations` | array of object or null | Optional in schema | — | — |
| `file_associations[].extension` | string | Optional in schema | — | The file extension, including the leading dot (e.g., '.oef'). |
| `file_associations[].description` | string | Optional in schema | — | A brief description of the file type. |
| `file_associations[].prog_id` | null or string | Optional in schema | — | Optional: The ProgID for the file association (e.g., 'MyApp.oef.1'). If omitted, one will be generated based on the application name and extension. |
| `file_associations[].icon` | null or string | Optional in schema | — | The path to the icon file for this file type, relative to the install directory. |
| `file_associations[].command` | string | Optional in schema | — | The command to execute when opening a file of this type. Use '%1' as a placeholder for the file path. |
| `file_associations[].mime_type` | null or string | Optional in schema | — | Optional: The MIME type for this file association (Linux only). If omitted, one will be derived from the extension (e.g., '.oef' -> 'application/x-oef'). |
| `file_associations[].bundle_path` | null or string | Optional in schema | — | macOS only: Path to the .app bundle to register associations for. |
| `file_associations[].features` | array of string or null | Optional in schema | — | Optional list of feature ids that gate this association. When null or empty, the association is always registered. When set, it is only registered if at least one referenced feature is selected. |
| `services` | array of object or null | Optional in schema | — | — |
| `services[].require` | null or string | Optional in schema | — | Optional OS predicate that must be true for this service to be installed. Use os.isWindows, os.isLinux, or os.isMacOS/os.isOSX to target the platform service manager. |
| `services[].name` | string | Optional in schema | — | Service name. On macOS this is used as the launchd Label; reverse-DNS names are recommended. |
| `services[].display_name` | null or string | Optional in schema | — | Optional display name for platforms that distinguish it from the service name. |
| `services[].description` | null or string | Optional in schema | — | Optional service description. |
| `services[].scope` | string | Optional in schema | — | Service scope: system or user. Windows supports system only. Defaults to system. |
| `services[].enabled` | boolean | Optional in schema | — | Whether the service should be enabled for startup. Defaults to true. |
| `services[].start` | boolean | Optional in schema | — | Whether the service should be started immediately after installation. Defaults to false. |
| `services[].executable` | string | Optional in schema | — | Path to the service executable. String values support PolyInstall path placeholders. |
| `services[].arguments` | array of string or null | Optional in schema | — | Optional command-line arguments passed to the service executable. |
| `services[].working_directory` | null or string | Optional in schema | — | Optional working directory. String values support PolyInstall path placeholders. |
| `services[].restart` | null or string | Optional in schema | — | Optional restart policy. Supported values are platform-specific. |
| `services[].environment` | null or object | Optional in schema | — | Optional environment variables for service managers that support them. |
| `services[].features` | array of string or null | Optional in schema | — | Optional feature ids that gate this service. When null or empty, the service always applies. |
| `tasks` | null or object | Optional in schema | — | — |
| `tasks.pre_install` | array of object or null | Optional in schema | — | Tasks that run after the user confirms the install destination, before any files are copied to disk. |
| `tasks.pre_install[].require` | null or string | Optional in schema | — | Optional OS predicate that must be true for this task to run. Supported values: os.isWindows/os.is_windows, os.isLinux/os.is_linux, os.isOSX/os.is_osx, os.isMacOS/os.is_macos, os.isUnix/os.is_unix (Linux or macOS). If omitted the task always runs. |
| `tasks.pre_install[].action` | string | Optional in schema | — | The action to perform. One of: create_shortcut, write_registry (Windows only), create_desktop_entry (Linux only), set_permissions (Linux/macOS only), add_to_path, set_environment_variable (machine scope on Windows/Linux), check_prerequisite (install phases only), file_association. |
| `tasks.pre_install[].parameters` | null or object | Optional in schema | — | Key/value map of parameters for the chosen action. Keys are snake_case strings. |
| `tasks.pre_install[].features` | array of string or null | Optional in schema | — | Optional list of feature ids that gate this task. When null or empty, the task always runs (subject to require). When set, the task only runs if at least one referenced feature is selected. |
| `tasks.post_install` | array of object or null | Optional in schema | — | Tasks that run after all files have been copied to the install directory and the installation is complete. |
| `tasks.post_install[].require` | null or string | Optional in schema | — | Optional OS predicate that must be true for this task to run. Supported values: os.isWindows/os.is_windows, os.isLinux/os.is_linux, os.isOSX/os.is_osx, os.isMacOS/os.is_macos, os.isUnix/os.is_unix (Linux or macOS). If omitted the task always runs. |
| `tasks.post_install[].action` | string | Optional in schema | — | The action to perform. One of: create_shortcut, write_registry (Windows only), create_desktop_entry (Linux only), set_permissions (Linux/macOS only), add_to_path, set_environment_variable (machine scope on Windows/Linux), check_prerequisite (install phases only), file_association. |
| `tasks.post_install[].parameters` | null or object | Optional in schema | — | Key/value map of parameters for the chosen action. Keys are snake_case strings. |
| `tasks.post_install[].features` | array of string or null | Optional in schema | — | Optional list of feature ids that gate this task. When null or empty, the task always runs (subject to require). When set, the task only runs if at least one referenced feature is selected. |
| `tasks.pre_uninstall` | array of object or null | Optional in schema | — | Tasks that run at the very start of uninstall, before the Add/Remove Programs entry is removed and before any installed files are deleted from disk. Installed files are still fully accessible here. Only file_association tasks are allowed. |
| `tasks.pre_uninstall[].require` | null or string | Optional in schema | — | Optional OS predicate that must be true for this task to run. Supported values: os.isWindows/os.is_windows, os.isLinux/os.is_linux, os.isOSX/os.is_osx, os.isMacOS/os.is_macos, os.isUnix/os.is_unix (Linux or macOS). If omitted the task always runs. |
| `tasks.pre_uninstall[].action` | string | Optional in schema | — | The action to perform. One of: create_shortcut, write_registry (Windows only), create_desktop_entry (Linux only), set_permissions (Linux/macOS only), add_to_path, set_environment_variable (machine scope on Windows/Linux), check_prerequisite (install phases only), file_association. |
| `tasks.pre_uninstall[].parameters` | null or object | Optional in schema | — | Key/value map of parameters for the chosen action. Keys are snake_case strings. |
| `tasks.pre_uninstall[].features` | array of string or null | Optional in schema | — | Optional list of feature ids that gate this task. When null or empty, the task always runs (subject to require). When set, the task only runs if at least one referenced feature is selected. |
| `tasks.post_uninstall` | array of object or null | Optional in schema | — | Tasks that run after pre_uninstall tasks — but STILL BEFORE files are deleted from disk and BEFORE the Add/Remove Programs entry is removed. Despite its name, post_uninstall does not execute after the installation has been cleaned up. Both pre_uninstall and post_uninstall run while installed files are still present. Only file_association tasks are allowed. Use post_uninstall for tasks that must follow pre_uninstall sequentially (e.g., stopping a service before removing its config) rather than for tasks that need the install tree to be gone. |
| `tasks.post_uninstall[].require` | null or string | Optional in schema | — | Optional OS predicate that must be true for this task to run. Supported values: os.isWindows/os.is_windows, os.isLinux/os.is_linux, os.isOSX/os.is_osx, os.isMacOS/os.is_macos, os.isUnix/os.is_unix (Linux or macOS). If omitted the task always runs. |
| `tasks.post_uninstall[].action` | string | Optional in schema | — | The action to perform. One of: create_shortcut, write_registry (Windows only), create_desktop_entry (Linux only), set_permissions (Linux/macOS only), add_to_path, set_environment_variable (machine scope on Windows/Linux), check_prerequisite (install phases only), file_association. |
| `tasks.post_uninstall[].parameters` | null or object | Optional in schema | — | Key/value map of parameters for the chosen action. Keys are snake_case strings. |
| `tasks.post_uninstall[].features` | array of string or null | Optional in schema | — | Optional list of feature ids that gate this task. When null or empty, the task always runs (subject to require). When set, the task only runs if at least one referenced feature is selected. |
| `features` | array of object or null | Optional in schema | — | — |
| `features[].id` | string | Optional in schema | — | Unique identifier referenced by files[], tasks[], and file_associations[] entries. Lowercase snake_case is recommended. |
| `features[].name` | string | Optional in schema | — | Human-readable name shown in the installer's features step. |
| `features[].description` | null or string | Optional in schema | — | Short description shown alongside the feature checkbox in the installer. |
| `features[].default_selected` | boolean | Optional in schema | — | Whether the feature is pre-checked on a fresh install. Defaults to true. |
| `feature_index` | null or object | Optional in schema | — | — |
| `feature_index.core_files` | array of string | Optional in schema | — | Relative payload paths that are always installed regardless of selected features. |
| `feature_index.feature_files` | object | Optional in schema | — | Map of feature id → relative payload paths that belong to that feature. A file may appear under multiple features. |
