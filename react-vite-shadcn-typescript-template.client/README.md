# Gymbert web client

See the [root launch and test guide](../README.md). The React entry point reads the cookie session and chooses the landing page or private thread. The client only contacts same-origin ASP.NET endpoints. It receives a CSRF token and display state. No provider credentials belong here.

The [Gymbert feature](src/features/gymbert) owns the landing page, onboarding, workout cards, replies, optional Telegram linking and settings. The original SVG mascot and favicon live in `public`. Display fonts ship locally.
