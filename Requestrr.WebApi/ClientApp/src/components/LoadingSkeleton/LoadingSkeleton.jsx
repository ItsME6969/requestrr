function LoadingSkeleton() {
  return (
    <div className="app-skeleton" role="status" aria-label="Loading Requestrr">
      <aside className="app-skeleton-sidebar">
        <div className="skeleton-block skeleton-logo" />
        <div className="skeleton-nav-list">
          {[1, 2, 3, 4, 5, 6, 7].map(item => <div className="skeleton-block skeleton-nav-item" key={item} />)}
        </div>
      </aside>
      <main className="app-skeleton-main">
        <div className="skeleton-block skeleton-toggle" />
        <div className="skeleton-hero">
          <div className="skeleton-block skeleton-title" />
          <div className="skeleton-block skeleton-subtitle" />
        </div>
        <section className="skeleton-card">
          <div className="skeleton-card-header">
            <div className="skeleton-block skeleton-card-title" />
            <div className="skeleton-block skeleton-action" />
          </div>
          <div className="skeleton-card-body">
            <div className="skeleton-block skeleton-section-title" />
            <div className="skeleton-block skeleton-field wide" />
            <div className="skeleton-block skeleton-field" />
            <div className="skeleton-block skeleton-field" />
          </div>
        </section>
      </main>
    </div>
  );
}

export default LoadingSkeleton;
