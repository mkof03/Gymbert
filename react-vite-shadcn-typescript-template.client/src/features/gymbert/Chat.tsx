import { useEffect, useRef, useState } from "react";
import {
  ChevronRight,
  Globe,
  LogOut,
  Plus,
  Send,
  Settings,
} from "lucide-react";
import { Button } from "@/shared/components/gymbert-ui/button";
import { Badge } from "@/shared/components/gymbert-ui/badge";
import { ChatBubble } from "@/shared/components/gymbert-ui/chat-bubble";
import { ChatHeader } from "@/shared/components/gymbert-ui/chat-header";
import { ChatTextarea } from "@/shared/components/gymbert-ui/chat-textarea";
import { Dialog } from "@/shared/components/gymbert-ui/dialog";
import { SettingAction, SettingLabel, SettingRow } from "@/shared/components/gymbert-ui/setting-row";
import { ScrollArea } from "@/shared/components/gymbert-ui/scroll-area";
import type { createApiFetch } from "@/features/auth/api/session";
import { Workout, type Card } from "./Workout";

type Entry = {
  role: string;
  text: string;
  at: string;
  card: Card | null;
  channel: string;
};
type State = {
  ready: boolean;
  demo: boolean;
  entries: Entry[];
  warning: string | null;
  linked: boolean;
  telegramAvailable: boolean;
  paused: boolean;
  aiAvailable: boolean;
  ai: boolean;
  fixtures: string[];
};
type Panel = "settings" | "fixture" | "delete" | "clear" | "link";

export function Chat({ api }: { api: ReturnType<typeof createApiFetch> }) {
  const [data, setData] = useState<State>();
  const [error, setError] = useState("");
  const [draft, setDraft] = useState("");
  const [busy, setBusy] = useState(false);
  const [optimistic, setOptimistic] = useState<Entry>();
  const [streaming, setStreaming] = useState<string | null>(null);
  const [channel, setChannel] = useState("web");
  const [panel, setPanel] = useState<Panel>("settings");
  const [url, setUrl] = useState("");
  const modal = useRef<HTMLDialogElement>(null);
  const scroll = useRef<HTMLDivElement>(null);
  const last = data?.entries.at(-1)?.at;

  useEffect(() => {
    if (busy) return;
    const controller = new AbortController();
    async function load() {
      try {
        const response = await api("/api/chat", {
          signal: controller.signal,
          cache: "no-store",
        });
        if (!response.ok) throw Error();
        const state: State = await response.json();
        if (controller.signal.aborted) return;
        setData(state);
        setError((old) => (old.startsWith("Reconnecting") ? "" : old));
      } catch {
        if (!controller.signal.aborted) setError("Reconnecting to Gymbert…");
      }
    }
    void load();
    const timer = setInterval(() => {
      if (!document.hidden) void load();
    }, 4500);
    return () => {
      controller.abort();
      clearInterval(timer);
    };
  }, [api, busy]);

  useEffect(() => {
    if (scroll.current) scroll.current.scrollTop = scroll.current.scrollHeight;
  }, [last, optimistic, streaming]);

  function open(next: Panel) {
    setError("");
    setPanel(next);
    if (!modal.current?.open) modal.current?.showModal();
  }
  async function send(text: string) {
    text = text.trim();
    if (busy || !text) return;
    setBusy(true);
    setError("");
    setDraft("");
    setOptimistic({ role: "you", text, channel, at: new Date().toISOString(), card: null });
    setStreaming("");
    let accepted = false;
    try {
      const response = await api("/api/chat/reply-stream", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ text, channel }),
      });
      if (!response.ok || !response.body) throw Error();
      const reader = response.body.getReader();
      const decoder = new TextDecoder();
      let pending = "";
      let finished = false;
      try {
        while (true) {
          const { value, done } = await reader.read();
          pending += decoder.decode(value, { stream: !done });
          const lines = pending.split("\n");
          pending = lines.pop() ?? "";
          for (const line of lines) {
            if (!line.trim()) continue;
            const event = JSON.parse(line);
            if (event.type === "accepted") {
              accepted = true;
              setData(event.state);
              setOptimistic(undefined);
            } else if (event.type === "delta") {
              setStreaming(old => (old ?? "") + event.text);
              if (!window.matchMedia("(prefers-reduced-motion: reduce)").matches)
                await new Promise(resolve => setTimeout(resolve, 18));
            } else if (event.type === "done") {
              setData(event.state);
              finished = true;
            }
          }
          if (done) break;
        }
      } finally {
        reader.releaseLock();
      }
      if (!finished) throw Error();
    } catch {
      if (!accepted) setDraft(text);
      setError("Couldn’t finish that reply. Chat history will reconnect.");
    } finally {
      setOptimistic(undefined);
      setStreaming(null);
      setBusy(false);
    }
  }

  async function act(action: string, body: object = {}) {
    if (busy) return;
    setBusy(true);
    setError("");
    try {
      const response = await api(
        action === "logout" ? "/api/auth/logout" : "/api/chat/" + action,
        {
          method: "POST",
          body: JSON.stringify(body),
          headers: { "Content-Type": "application/json" },
        },
      );
      if (!response.ok) throw Error();
      if (action === "logout" || action === "delete") {
        location.replace("/");
        return;
      }
      const next = await response.json();
      if (next.url) {
        setUrl(next.url);
        return;
      }
      setData(next);
      if (action === "unlink") {
        setChannel("web");
        setUrl("");
      }
      if (action === "reply") setDraft("");
      if (["clear", "fixture", "finish", "link"].includes(action))
        modal.current?.close();
    } catch {
      setError("Couldn’t complete that. Check your connection and try again.");
    } finally {
      setBusy(false);
    }
  }
  if (!data)
    return (
      <main className="center" role="status">
        {error || "Opening your chat…"}
      </main>
    );
  const { demo, linked, paused, ready } = data;
  const entries = optimistic ? [...data.entries.slice(-149), optimistic] : data.entries;
  const connection = (
    <SettingRow>
      <div>
        <strong>Telegram{demo && " simulator"}</strong>
        <p>
          {linked
            ? "Linked"
            : data.telegramAvailable
              ? "Optional"
              : "Bot isn’t configured"}
        </p>
      </div>
      {data.telegramAvailable && (
        <Button
          variant="outline"
          size="compact"
          disabled={busy}
          onClick={() => (linked ? act("unlink") : open("link"))}
        >
          {linked ? "Unlink" : "Link"}
        </Button>
      )}
    </SettingRow>
  );
  const aiConsent = (
    <SettingRow>
      {data.aiAvailable || data.ai ? (
        <label className="flex w-full items-start justify-between gap-4">
          <div>
            <strong>Personalized AI chat</strong>
            <p>
              With your permission, Gymbert sends recent chat messages and calculated workout
              summaries to OpenAI to generate replies and workout reactions. Gymbert does not attach account IDs or credentials. Avoid including private details in your messages. OpenAI API data is not used for model training by
              default, and safety logs may be retained for up to 30 days or longer in exceptional
              circumstances. Gymbert retains up to 150 chat entries until you clear or delete them.
              Turn this off any time in Settings to stop future sharing.
            </p>
            <p><a className="underline" href="https://developers.openai.com/api/docs/guides/your-data" target="_blank" rel="noreferrer">OpenAI data controls</a></p>
          </div>
          <input type="checkbox" role="switch" aria-label="Allow personalized AI chat" checked={data.ai}
            disabled={busy || (!data.aiAvailable && !data.ai)} onChange={e => act("ai", {enabled: e.target.checked})} />
        </label>
      ) : <p>AI chat is currently unavailable. Your workout summaries remain available.</p>}
    </SettingRow>
  );
  const settings = (
    <Dialog
      ref={modal}
      title={{
        settings: "Settings",
        fixture: "Log a sample",
        clear: "Clear chat?",
        delete: "Delete data?",
        link: "Link Telegram",
      }[panel]}
    >
      {panel === "settings" && (
        <>
          <SettingRow>
            <strong>Hevy</strong>
            <span>{demo ? "Sample data only" : "Connected"}</span>
          </SettingRow>
          {connection}
          <SettingLabel>
            <div>
              <strong>Pause workout messages</strong>
              <p>Stay linked. Direct replies still work.</p>
            </div>
            <input
              type="checkbox"
              role="switch"
              checked={paused}
              disabled={busy}
              onChange={(e) => act("pause", { enabled: e.target.checked })}
            />
          </SettingLabel>
          {aiConsent}
          <SettingAction onClick={() => location.assign("/?view=website")} disabled={busy}>
            Main website <Globe size={18} />
          </SettingAction>
          <SettingAction onClick={() => open("clear")}>
            Clear chat history <ChevronRight size={18} />
          </SettingAction>
          <SettingAction className="danger" onClick={() => open("delete")}>
            Delete my data <ChevronRight size={18} />
          </SettingAction>
          <SettingAction
            onClick={() => act("logout")}
            disabled={busy}
          >
            {demo ? "End demo & erase session" : "Sign out"}{" "}
            <LogOut size={18} />
          </SettingAction>
        </>
      )}
      {panel === "link" &&
        (linked ? (
          <p>Telegram linked. You can close this window.</p>
        ) : (
          <>
            <p>
              {demo
                ? "Simulate the bot in this chat. No Telegram account needed and nothing leaves your computer."
                : "Workout summaries and replies to your bot messages will go to your private Telegram chat. Unlink any time in Settings."}
            </p>
            {!demo && url && (
              <>
                <Button
                  nativeButton={false}
                  render={<a href={url} target="_blank" rel="noreferrer" />}
                >
                  Open Telegram <Send size={18} />
                </Button>
                <p>
                  Tap Start in Telegram. This private link expires in 10
                  minutes. Don’t share it.
                </p>
              </>
            )}
            <Button variant="primary" disabled={busy} onClick={() => act("link")}>
              {demo
                ? "Link simulator"
                : url
                  ? "Get a new link"
                  : "Create private link"}
            </Button>
            {url && (
              <Button
                variant="outline"
                disabled={busy}
                onClick={() => act("unlink")}
              >
                Cancel link
              </Button>
            )}
          </>
        ))}
      {panel === "fixture" && (
        <>
          <p>Pick a fictional workout to see Gymbert’s reaction.</p>
          {data.fixtures.map((item, index) => (
            <SettingAction
              key={item}
              disabled={busy}
              onClick={() => act("fixture", { index })}
            >
              {item}
              <Plus size={18} />
            </SettingAction>
          ))}
        </>
      )}
      {(panel === "delete" || panel === "clear") && (
        <>
          <p>
            {panel === "clear"
              ? "Permanently erase Gymbert’s messages and workout cards. Your connections and preferences stay."
              : "Erase all your Gymbert data, unlink accounts and sign out. This can’t be undone."}{" "}
            Your Hevy workouts and existing Telegram copies won’t change.
          </p>
          <Button variant="secondary" disabled={busy} onClick={() => act(panel)}>
            {panel === "clear" ? "Clear history" : "Delete my data"}
          </Button>
          <Button variant="outline" onClick={() => open("settings")}>
            Cancel
          </Button>
        </>
      )}
      {error && <p role="alert">{error}</p>}
    </Dialog>
  );
  if (!ready)
    return (
      <main className="center">
        <div className="onboarding">
          <img src="/favicon.svg" width={64} alt="" />
          <h1>Hevy connected</h1>
          <p>
            Finish a workout to get your first reaction. Want Gymbert in your
            pocket too?
          </p>
          {connection}
          {aiConsent}
          <Button
            variant="primary"
            onClick={() => act("finish")}
            disabled={busy}
          >
            {linked ? "Open chat" : "Continue on the web"}
          </Button>
          {error && <p role="alert">{error}</p>}
        </div>
        {settings}
      </main>
    );

  return (
    <main className="chat">
      <ChatHeader
        avatar={<img src="/favicon.svg" width={48} alt="" />}
        title="Gymbert"
        description={
          <>
            {demo ? "Local demo · Sample data" : "Private chat"}
            {paused ? " · Paused" : ""}{!data.aiAvailable ? " · AI unavailable" : !data.ai ? " · AI off" : ""}
          </>
        }
        actions={
          <Button
            aria-label="Settings"
            variant="ghost"
            size="icon"
            onClick={() => open("settings")}
          >
            <Settings className="size-6" />
          </Button>
        }
      />
      {demo && (
        <div className="demo">
          <Button variant="outline" size="compact" disabled={paused || busy} onClick={() => open("fixture")}>
            <Plus size={17} />
            {paused ? "Samples paused" : "Sample workout"}
          </Button>
          {linked ? (
            <select
              aria-label="Simulated channel"
              value={channel}
              onChange={(e) => setChannel(e.target.value)}
            >
              <option value="web">Web</option>
              <option value="telegram">Telegram demo</option>
            </select>
          ) : (
            <Button variant="outline" size="compact" onClick={() => open("link")}>
              <Send size={15} />
              Try Telegram
            </Button>
          )}
        </div>
      )}
      <ScrollArea className="flex-1 min-h-0" viewportRef={scroll} viewportProps={{ className: "thread", role: "log", "aria-label": "Chat history" }}>
        {!entries.length && (
          <div className="center">
            <img src="/gymbert2.svg" alt="" width={165} />
            <strong>I’m here. Figuratively.</strong>
            <p>
              {paused
                ? "Workout messages are paused. Send me a message anytime."
                : demo
                  ? "Try a sample workout or say hi."
                  : "Finish a workout in Hevy or say hi."}
            </p>
          </div>
        )}
        {entries.map((entry, i) => (
          <ChatBubble
            key={entry.at + i}
            variant={entry.role === "you" ? "user" : "other"}
            avatar={entry.role === "gymbert" && <img src="/favicon.svg" alt="Gymbert" width={34} />}
            attachment={entry.card && <Workout card={entry.card} />}
            metadata={
              <>
                {entry.channel === "telegram" && "Telegram · "}
                {new Date(entry.at).toLocaleTimeString([], {
                  hour: "numeric",
                  minute: "2-digit",
                })}
              </>
            }
          >
            {entry.text}
          </ChatBubble>
        ))}
        {streaming !== null && (
          <ChatBubble variant="other" avatar={<img src="/favicon.svg" alt="Gymbert" width={34} />}>
            {streaming || <span className="animate-pulse motion-reduce:animate-none">Gymbert is typing…</span>}
          </ChatBubble>
        )}
      </ScrollArea>
      <div className="compose">
        {!data.ai && data.aiAvailable && <Button variant="outline" size="compact" className="mb-3 text-sm" onClick={() => open("settings")}>Enable personalized AI</Button>}
        {(data.warning || error) && <p role="alert">{error || data.warning}</p>}
        <div className="mb-[13px] flex flex-wrap items-center gap-[9px] max-[740px]:gap-1.5">
          {["Compare sets", "Any PRs?", "Roast me"].map((text) => (
            <Badge
              key={text}
              disabled={busy}
              onClick={() => void send(text)}
            >
              {text}
            </Badge>
          ))}
        </div>
        <ChatTextarea
          aria-label="Message Gymbert"
          maxLength={400}
          busy={busy}
          value={draft}
          onChange={setDraft}
          onSend={() => void send(draft)}
          placeholder={channel === "telegram" ? "Reply as Telegram…" : "Message Gymbert…"}
        />
      </div>
      {settings}
    </main>
  );
}




