import React, { createContext, useContext, useState } from 'react';
import { api, session, type AuthUser } from '../utils/api';

interface AuthState {
  user: AuthUser | null;
  login: (email: string, password: string) => Promise<void>;
  logout: () => void;
}

const AuthContext = createContext<AuthState | null>(null);

export const AuthProvider: React.FC<{ children: React.ReactNode }> = ({ children }) => {
  const [user, setUser] = useState<AuthUser | null>(session.get);

  const login = async (email: string, password: string) => {
    const signedIn = await api.login(email, password);
    session.set(signedIn);
    setUser(signedIn);
  };

  const logout = () => {
    session.set(null);
    setUser(null);
  };

  return <AuthContext.Provider value={{ user, login, logout }}>{children}</AuthContext.Provider>;
};

export function useAuth(): AuthState {
  const context = useContext(AuthContext);
  if (!context) throw new Error('useAuth must be used inside AuthProvider');
  return context;
}
