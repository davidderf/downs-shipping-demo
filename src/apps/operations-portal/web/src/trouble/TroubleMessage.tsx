export function TroubleMessage({ onTryAgain }: { onTryAgain: () => void }) {
  return (
    <>
      <p role="alert">
        <svg viewBox="0 0 24 24" aria-hidden="true">
          <path
            fill="currentColor"
            fillRule="evenodd"
            d="M12 2 1 21h22L12 2Zm-1.2 7h2.4v6h-2.4V9Zm0 7.6h2.4V19h-2.4v-2.4Z"
          />
        </svg>
        <span>
          We&apos;re having trouble loading this page. Please try again in a few
          minutes.
        </span>
      </p>
      <button type="button" onClick={onTryAgain}>
        Try again
      </button>
    </>
  )
}
