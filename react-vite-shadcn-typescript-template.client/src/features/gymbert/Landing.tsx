import { useRef, useState } from "react";
import { ArrowUpRight, Play } from "lucide-react";
import type { Session, createApiFetch } from "@/features/auth/api/session";
import { Button } from "@/shared/components/gymbert-ui/button";
import {
  Accordion,
  AccordionContent,
  AccordionItem,
  AccordionTrigger,
} from "@/shared/components/gymbert-ui/accordion";
import { Dialog } from "@/shared/components/gymbert-ui/dialog";
import { Logo, LogoMark } from "@/shared/components/gymbert-ui/logo";
import { Ticker } from "@/shared/components/gymbert-ui/ticker";
import { Quip } from "@/shared/components/gymbert-ui/quip";

const quipItems = [
  ["Nice PR, bro.", "My absence is working."],
  ["Your rest timer", "Has its own rest timer."],
  ["Huge lift, bro.", "I supervised remotely."],
  ["Leg day?", "Nahh I'm out."],
  ["You did the reps.", "I did the group chat."],
] as const;

const tickerItems = [
  "PR hype",
  "Friendly roasts",
  "Zero spotting",
  "Workout breakdowns",
  "All talk",
];

const steps = [
  [
    "Connect Hevy",
    "Sign in with Hevy to give Gymbert read-only access to your workouts.",
  ],
  [
    "Finish a workout",
    "He checks your working sets against the last time you did each lift. He takes full credit for every PR.",
  ],
  [
    "Talk back",
    "Ask for the numbers or a roast in your private chat. Link Telegram if you want him in your pocket.",
  ],
];
const faq = [
  [
    "Will Gymbert post to my Hevy feed?",
    "No. He reads workout data and replies privately. Your feed, routines and workouts stay untouched.",
  ],
  [
    "What if I lift less weight?",
    "More reps can mean more work. Gymbert compares weight, reps, total volume and estimated max for matching exercises. He never nags you about rest days.",
  ],
  [
    "Do I need Telegram?",
    "No. Everything works here. If you choose to link Telegram, you can pause workout messages or unlink it in Settings.",
  ],
  [
    "What happens to my data?",
    "Gymbert keeps your connection and up to 150 chat entries, including workout summaries. Clear chat or delete your account in Settings. Local demos use fictional workouts. AI replies require a separate opt-in to OpenAI processing.",
  ],
];

export function Landing({
  session,
  api,
}: {
  session: Session;
  api: ReturnType<typeof createApiFetch>;
}) {
  const modal = useRef<HTMLDialogElement>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState(
    location.search.includes("authError")
      ? "Hevy sign-in didn’t finish. Please try again."
      : "",
  );
  async function enter(demo: boolean) {
    setBusy(true);
    setError("");
    try {
      const response = await api(demo ? "/api/auth/demo" : "/api/auth/login", {
        method: "POST",
      });
      if (!response.ok) throw Error();
      location.assign(demo ? "/" : (await response.json()).url);
    } catch {
      setBusy(false);
      setError("Couldn’t start your session. Refresh and try again.");
    }
  }
  const start = () => {
    if (session.user) {
      location.assign("/");
      return;
    }
    setError("");
    modal.current?.showModal();
  };
  const demo = (
    <Button variant="outline" disabled={busy} onClick={() => enter(true)}>
      <Play className="size-[17px]" fill="currentColor" aria-hidden="true" />
      Try the demo
    </Button>
  );
  return (
    <main className="landing">
      <header className="bar">
        <div className="wrap">
          <Logo href="#" />
          <nav>
            <a href="#how">How it works</a>
            <a href="#faq">FAQ</a>
          </nav>
          <Button variant="secondary" size="compact" onClick={start}>
            <img src="/hevy-icon.svg" alt="" className="size-[19px] shrink-0 brightness-0 invert" aria-hidden="true" />
            {session.user ? "Open chat" : "Connect Hevy"} <ArrowUpRight className="size-[19px]" aria-hidden="true" />
          </Button>
        </div>
      </header>
      <section className="hero wrap">
        <div className="intro">
          <h1>
            <span className="hero-word">Your</span>{" "}
            <span className="hero-word" style={{ animationDelay: "70ms" }}>gym</span>{" "}
            <span className="hero-word" style={{ animationDelay: "140ms" }}>bro</span>
            <br />
            <span className="hero-word" style={{ animationDelay: "210ms" }}>who’s</span>{" "}
            <span className="hero-word" style={{ animationDelay: "280ms" }}>never</span>
            <br />
            <em className="hero-word" style={{ animationDelay: "350ms" }}>there.</em>
          </h1>
          <div className="buttons">
            <Button onClick={start}>
              <img src="/hevy-icon.svg" alt="" className="size-[22px] shrink-0 brightness-0 invert" aria-hidden="true" />
              {session.user ? "Open chat" : "Connect Hevy"}
              <ArrowUpRight
                className="size-[19px] max-[900px]:hidden"
                aria-hidden="true"
              />
            </Button>
            {!session.user && session.demoAvailable && demo}
          </div>
          {error && <p role="alert">{error}</p>}
        </div>
        <div className="illustration">
          <img
            src="/gymbert2.svg"
            alt="Gymbert, a ghost in a sweatband, looking smug"
          />
          <Quip
              items={quipItems}
              className="absolute top-[53%] right-[4%] max-[740px]:top-[56%]"
              tailClassName="max-[740px]:left-[32%]"
            />
        </div>
      </section>
      <Ticker items={tickerItems} />
      <section id="how" className="wrap below">
        <h2>How it works</h2>
        <ol>
          {steps.map(([title, text], i) => (
            <li key={title}>
              <b>0{i + 1}</b>
              <h3>{title}</h3>
              <p>{text}</p>
            </li>
          ))}
        </ol>
      </section>
      <section id="faq" className="wrap below faq">
        <h2>FAQ</h2>
        <Accordion multiple>
          {faq.map(([question, answer]) => (
            <AccordionItem key={question} value={question}>
              <AccordionTrigger>{question}</AccordionTrigger>
              <AccordionContent>
                <p>{answer}</p>
              </AccordionContent>
            </AccordionItem>
          ))}
        </Accordion>
      </section>
      <footer className="wrap">
        <Logo href="#" size="compact" />
        <Button variant="secondary" size="compact" onClick={start}>
          <img src="/hevy-icon.svg" alt="" className="size-[19px] shrink-0 brightness-0 invert" aria-hidden="true" />
          {session.user ? "Open chat" : "Connect Hevy"} <ArrowUpRight className="size-[18px]" aria-hidden="true" />
        </Button>
      </footer>
      <Dialog
        ref={modal}
        title="Meet Gymbert"
        description="Connect Hevy for private reactions to your workouts. Gymbert reads workout history and can’t change your lifts or post to your feed."
        icon={<LogoMark size={60} />}
      >
        {session.configured ? (
          <Button disabled={busy} onClick={() => enter(false)}>
            <img src="/hevy-icon.svg" alt="" className="size-[22px] shrink-0 brightness-0 invert" aria-hidden="true" />
            Continue with Hevy
            <ArrowUpRight className="size-[19px]" aria-hidden="true" />
          </Button>
        ) : (
          <p className="notice">
            Hevy sign-in isn’t configured yet.
            {session.demoAvailable &&
              " Try a private local session with sample workouts instead."}
          </p>
        )}
        {session.demoAvailable && demo}
        {error && <p role="alert">{error}</p>}
      </Dialog>
    </main>
  );
}

