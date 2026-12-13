-- Ejerce: banco de 8 registros de 16 bits con un puerto de escritura y dos puertos de lectura sincronos (registro r0 fijo en cero, estilo RISC).
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity rm_regfile_2r1w is
  port (
    clk   : in  std_logic;
    we    : in  std_logic;
    wa    : in  unsigned(2 downto 0);
    wd    : in  std_logic_vector(15 downto 0);
    ra1   : in  unsigned(2 downto 0);
    ra2   : in  unsigned(2 downto 0);
    rd1   : out std_logic_vector(15 downto 0);
    rd2   : out std_logic_vector(15 downto 0)
  );
end entity rm_regfile_2r1w;

architecture rtl of rm_regfile_2r1w is
  type regs_t is array (0 to 7) of std_logic_vector(15 downto 0);
  signal regs : regs_t := (others => (others => '0'));
begin
  process (clk)
  begin
    if rising_edge(clk) then
      if we = '1' and wa /= 0 then
        regs(to_integer(wa)) <= wd;
      end if;
      rd1 <= regs(to_integer(ra1));
      rd2 <= regs(to_integer(ra2));
    end if;
  end process;
end architecture rtl;
