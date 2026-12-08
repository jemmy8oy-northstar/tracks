import { useState, type FormEvent } from 'react';
import { Button, Input } from './ui';
import { useClearLastFmMutation, useSetLastFmMutation } from '../api/generatedApi';

const note = { color: 'var(--text-secondary)', fontSize: '0.95rem' } as const;

const link = { color: 'var(--text-primary)', textDecoration: 'underline' } as const;

// The API's problem details carry the reason in `detail` ("A Last.fm username is 2 to 15 ..."); anything else gets a generic line.
const saveError = (error: unknown) => {
  const detail = (error as { data?: { detail?: unknown } } | undefined)?.data?.detail;
  return typeof detail === 'string' ? detail : 'Could not save that. Please try again.';
};

// BEH-CONNECT-5: Spotify has no slot left, so songs come from Last.fm, which Spotify can scrobble to.
export const LastFmSteps = ({ onSaved }: { onSaved: () => void }) => {
  const [username, setUsername] = useState('');
  const [save, { isLoading, error, reset }] = useSetLastFmMutation();

  const onSubmit = (event: FormEvent) => {
    event.preventDefault();
    void save({ lastFmUsernameRequest: { username } }).unwrap().then(onSaved, () => undefined);
  };

  return (
    <div className="glass" style={{ padding: '24px', maxWidth: '480px', margin: '0 auto', textAlign: 'left' }}>
      <h2 style={{ fontSize: '1.15rem', marginBottom: '8px' }}>Spotify is full, use Last.fm instead</h2>
      <p style={{ ...note, marginBottom: '16px' }}>
        Tracks can't take any more Spotify connections. Last.fm can listen to Spotify for you, in three steps.
      </p>
      <ol style={{ paddingLeft: '20px', ...note, display: 'grid', gap: '8px', marginBottom: '16px' }}>
        <li>
          Make a Last.fm account at{' '}
          <a href="https://www.last.fm/join" target="_blank" rel="noreferrer" style={link}>last.fm/join</a>.
        </li>
        <li>
          In{' '}
          <a href="https://www.last.fm/settings/applications" target="_blank" rel="noreferrer" style={link}>Last.fm settings</a>, connect
          Spotify scrobbling.
        </li>
        <li>Type your Last.fm username below and save it.</li>
      </ol>
      <form onSubmit={onSubmit} style={{ display: 'grid', gap: '12px' }}>
        <Input
          label="Last.fm username"
          value={username}
          autoComplete="off"
          autoCapitalize="none"
          spellCheck={false}
          error={error ? saveError(error) : undefined}
          onChange={(event) => {
            setUsername(event.target.value);
            if (error) reset();
          }}
        />
        <Button type="submit" loading={isLoading}>
          Save
        </Button>
      </form>
    </div>
  );
};

// A saved username: which Last.fm user songs come from, and a way to stop.
export const LastFmConnected = ({ username, onChanged }: { username: string; onChanged: () => void }) => {
  const [clear, { isLoading }] = useClearLastFmMutation();

  return (
    <div style={{ marginTop: '16px' }}>
      <p style={note}>
        Songs come from Last.fm user <strong style={{ color: 'var(--text-primary)' }}>{username}</strong>.
      </p>
      <Button variant="ghost" size="sm" loading={isLoading} onClick={() => void clear().unwrap().then(onChanged, () => undefined)}>
        Disconnect Last.fm
      </Button>
    </div>
  );
};
