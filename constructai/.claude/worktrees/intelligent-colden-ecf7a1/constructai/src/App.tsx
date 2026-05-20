import { BrowserRouter, Routes, Route } from "react-router-dom";
import HomePage from "./pages/HomePage";
import ConceptPage from "./pages/ConceptPage";
import BuildingPermitChat from "./features/BuildingPermitChat/BuildingPermitChat";

export default function App() {
  return (
    <BrowserRouter>
      <Routes>
        <Route path="/" element={<HomePage />} />
        <Route path="/concept" element={<ConceptPage />} />
      </Routes>
      <BuildingPermitChat />
    </BrowserRouter>
  );
}
