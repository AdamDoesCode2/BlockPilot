# BlockPilot redesign brief
English, US Windows desktop. Compact dark workspace chosen by the user. Operate / R1 Utility / I2 task actions. Top job: select Minecraft, preview a decision, deliberately enable bounded input, see the result. Memorable attribute: the game view and the next action are adjacent, while maintenance is separate. Preserve local inference and existing game protections.
# Direction
Use a charcoal native workbench, warm white text, restrained moss green actions, red only for stop. Segoe UI is intentional Windows familiarity. Native keyboard focus and accessible names remain. No decorative imagery: captured Minecraft is the product anchor. Session and App setup tabs separate play from maintenance. Layout containers replace overlapping absolute coordinates.
Guidance: https://github.com/agshinrajabov/no-slop-design (read README and SKILL). Adapted to existing WinForms; its HTML browser renderer and CSS linter do not validate native controls. Review native renders and bounds instead. No claim of running its web scoring tools.
Evidence: user screenshot showed title occlusion; installed binary remains 1.5; update feed responds; update exceptions only changed a hidden label. No logged evidence of the original network error. Separate update status, activity logging and finite deadlines address observability without inventing a network diagnosis.
Alternative considered: a light settings utility. User selected compact dark workspace.

Review: native renders inspected at 900/1080/1280 widths. Tightened spacing after first pass hid input controls. Critical actions stay outside scrolling content. 66 checks passed. No browser-linter grade claimed. Existing source retained to minimize risk to game control logic.
