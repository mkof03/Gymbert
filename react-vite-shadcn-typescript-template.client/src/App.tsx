import { useEffect, useState } from "react"
import { getSession, createApiFetch, type Session } from "@/features/auth/api/session"
import { Landing } from "@/features/gymbert/Landing"
import { Chat } from "@/features/gymbert/Chat"
import "./App.css"

export default function App() {
  const [session, setSession] = useState<Session>()
  const [failed, setFailed] = useState(false)
  useEffect(() => {
    const controller = new AbortController()
    getSession(controller.signal).then(setSession).catch(() => {
      if (!controller.signal.aborted) setFailed(true)
    })
    return () => controller.abort()
  }, [])
  if (!session) return <main className="center">
    <img width="72" src="/favicon.svg" alt="Gymbert" />
    {failed ? <><p>Can’t reach Gymbert. Check the server connection.</p>
      <button className="solid" onClick={() => location.reload()}>Retry</button></> : <p role="status">Getting a spot…</p>}
  </main>
  const api = createApiFetch(session.csrfToken, () => location.replace("/"))
  const showWebsite = new URLSearchParams(location.search).get("view") === "website"
  return session.user && !showWebsite ? <Chat api={api} /> : <Landing session={session} api={api} />
}
