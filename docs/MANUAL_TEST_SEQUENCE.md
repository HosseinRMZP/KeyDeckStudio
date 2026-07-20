# Manual sequence acceptance

This check validates the development-build flat sequence on real hardware. It does not
claim exclusive input, nested graphs, or Driver behavior.

1. Start the App and Agent unelevated with repository-local data.
2. Select the known external keyboard and an unused physical key.
3. In Keyboard Designer, add `NOTEPAD` as sequence step 1.
4. Enter `1000` in the delay field and add `DELAY` as sequence step 2.
5. Add `AUDIO` as sequence step 3 and select a local WAV, MP3, or WMA file.
6. Confirm that the editor shows exactly three numbered steps, then save the sequence.
7. Press the selected key on the laptop keyboard. No sequence step may run.
8. Press the selected key once on the selected external keyboard.
9. Confirm that Notepad opens once and audio starts about one second later.
10. For cancellation, create `DELAY 10000` followed by `AUDIO`, trigger it, then press Pause
    before ten seconds elapse. Audio must not start. Re-enable the Agent afterward.
11. Restart App and Agent, then repeat step 8 to confirm persistence.
12. Delete or replace the test binding when finished.

Expected limitations:

- Windows still receives the physical key in nonexclusive mode.
- Steps are sequential and stop on first failure, but application process readiness is not awaited.
- Text may appear only as the first sequence step.
- Nesting, parallel execution, retry, and toggle are not exposed.
- One delay is 50–10,000 ms and combined delay is limited to 30,000 ms per sequence.
