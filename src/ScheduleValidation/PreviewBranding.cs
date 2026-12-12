using System.Security.Cryptography;
using System.Text;

namespace ScheduleValidation;

internal static class PreviewBranding
{
    // Fixed application code only. Schedule input is never interpolated into JavaScript.
    private const string RawScript = """
        (() => {
          const hypeLines = [
            "JC is the man. The dependencies have spoken.",
            "JC doesn't chase deadlines. He makes them feel early.",
            "JC is what happens when the plan gets a software upgrade.",
            "JC shows up and the risk register starts deleting itself.",
            "JC has main-character energy and actually finishes the side quests.",
            "JC brings so much cool to the meeting, the laptop fans take a break.",
            "Milestone unlocked: remembering that JC is the man.",
            "The budget is an estimate. JC being cool is a fact.",
            "JC could turn a napkin sketch into a plan before the coffee gets cold.",
            "JC doesn't need a status update. The status is outstanding.",
            "JC is the reason the project has a plan instead of a support group.",
            "JC arrived. Please upgrade today's expectations accordingly."
          ];
          const roastLines = [
            "Dilt, your ETA needs its own fiction section.",
            "Dilt turned a two-minute update into a recurring meeting.",
            "Your plan isn't agile, Dilt. It's just running away from accountability.",
            "Dilt says 'almost done' like software says 'one minute remaining'.",
            "That wasn't a project kickoff, Dilt. That was a live demonstration of scope creep.",
            "Dilt's risk register just says 'ask JC' in twelve different fonts.",
            "Dilt has the confidence of a green build and the results of a merge conflict.",
            "Dilt doesn't miss milestones. He leaves them on read.",
            "Dilt's calendar has no conflicts. Nothing was planned in the first place.",
            "If guessing were billable, Dilt would fund the whole project.",
            "Dilt's 'quick fix' comes with three meetings and a sequel.",
            "Dilt, even the loading spinner wants you to get to the point."
          ];
          const lines = [...hypeLines, ...roastLines];
          const quote = document.getElementById("jc-quote");
          const hype = document.getElementById("jc-hype");
          const roast = document.getElementById("jc-roast");
          const autoButton = document.getElementById("jc-auto");
          const voiceButton = document.getElementById("jc-voice");
          const status = document.getElementById("jc-voice-status");
          const synthesis = window.speechSynthesis;
          let voiceEnabled = false;
          let autoHype = true;
          let last = null;
          let timer;
          function voiceOff(message) {
            voiceEnabled = false;
            if (synthesis) synthesis.cancel();
            voiceButton.textContent = "Enable voice";
            voiceButton.setAttribute("aria-pressed", "false");
            status.textContent = message;
          }
          function speak(text) {
            if (!voiceEnabled || document.hidden) return;
            // Never read client schedule data aloud or choose a remote voice.
            const voices = synthesis.getVoices().filter(voice => voice.localService);
            const voice = voices.find(voice => voice.lang.startsWith("en")) || voices[0];
            if (!voice) {
              voiceOff("No on-device voice available. The hype stays on screen.");
              return;
            }
            try {
              synthesis.cancel();
              const utterance = new SpeechSynthesisUtterance(text);
              utterance.voice = voice;
              utterance.rate = 0.95;
              utterance.onerror = event => {
                if (voiceEnabled && event.error !== "canceled" && event.error !== "interrupted") {
                  voiceOff("Voice paused by the browser. On-screen hype still works.");
                }
              };
              synthesis.speak(utterance);
            } catch {
              voiceOff("Voice unavailable here. JC is still cool in text.");
            }
          }
          function nextLine(pool = lines) {
            const options = pool.filter(line => line !== last);
            const line = options[Math.floor(Math.random() * options.length)];
            last = line;
            quote.textContent = line;
            speak(line);
          }
          function schedule() {
            clearTimeout(timer);
            if (autoHype && !document.hidden) {
              timer = setTimeout(() => { nextLine(); schedule(); }, 25000 + Math.random() * 20000);
            }
          }
          hype.addEventListener("click", () => { nextLine(hypeLines); schedule(); });
          roast.addEventListener("click", () => { nextLine(roastLines); schedule(); });
          autoButton.addEventListener("click", () => {
            autoHype = !autoHype;
            autoButton.textContent = autoHype ? "Auto hype: on" : "Auto hype: off";
            autoButton.setAttribute("aria-pressed", String(autoHype));
            if (!autoHype && synthesis) synthesis.cancel();
            schedule();
          });
          voiceButton.addEventListener("click", () => {
            if (voiceEnabled) {
              voiceOff("Voice off. Quiet confidence: activated.");
            } else {
              voiceEnabled = true;
              voiceButton.textContent = "Mute voice";
              voiceButton.setAttribute("aria-pressed", "true");
              status.textContent = "Voice on: occasional JC hype, using an on-device voice.";
              speak(quote.textContent);
            }
          });
          document.addEventListener("visibilitychange", () => {
            if (document.hidden && synthesis) synthesis.cancel();
            schedule();
          });
          window.addEventListener("pagehide", () => {
            clearTimeout(timer);
            if (synthesis) synthesis.cancel();
          });
          if (!synthesis || !("SpeechSynthesisUtterance" in window)) {
            voiceButton.disabled = true;
            status.textContent = "This browser is text-only. JC's coolness remains fully supported.";
          } else {
            synthesis.getVoices();
          }
          nextLine();
          schedule();
        })();
        """;

    // Browsers normalize CRLF in inline script text before checking a CSP hash.
    // Emit and hash the same LF-normalized text regardless of source checkout.
    internal static readonly string Script = RawScript.ReplaceLineEndings("\n");

    internal static string ScriptHash =>
        Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(Script)));

    internal const string Header = """
        <header class="brand">
        <p class="eyebrow">JC / SCHEDULE LAB</p>
        <p class="brand-title">Big plan.<br>Even bigger JC energy.</p>
        <p>JC makes plans. Dilt makes excuses. Luckily, we brought a schedule.</p>
        <aside class="hype" aria-label="JC hype and Dilt roast station">
        <p class="eyebrow">JC hype / Dilt roast station</p>
        <p id="jc-quote" role="status" aria-live="polite">JC is the man. The dependencies have spoken.</p>
        <div class="hype-controls"><button type="button" id="jc-hype">Hype JC</button>
        <button type="button" id="jc-roast">Roast Dilt</button>
        <button type="button" id="jc-auto" aria-pressed="true">Auto hype: on</button>
        <button type="button" id="jc-voice" aria-pressed="false" aria-describedby="jc-voice-status">Enable voice</button></div>
        <p id="jc-voice-status" class="hint">Silent by default. Enable voice for occasional spoken hype. No schedule data is read aloud.</p>
        <p class="hint">Need to focus? Switch Auto hype off to pause the rotating quotes.</p>
        <noscript>The buttons need JavaScript. JC being the man does not.</noscript>
        </aside></header><main>
        <p class="eyebrow project-label">THE PLAN, STARRING JC</p>
        """;

    internal const string Footer = """
        </main><footer><strong>Made with JC energy.</strong> Zero chaos promised. Zero chaos guaranteed? Let's not get carried away.
        <p>Hype: verified by JC. Schedule calculations: still awaiting Microsoft Project.</p></footer>
        """;
}
